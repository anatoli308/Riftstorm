"""Reader for cell map (``.map``) files, the map format of the original Dreadmyst client.

Layout (little endian), verified against all shipped map files:

    int32  size                     square map, size x size cells
    int32  texture_count
    cstr   texture_name * texture_count
    int32  cell_count               only cells that carry data
      int32  cell_id                y * size + x
      uint8  flags
      3 x    uint8 has_texture [, int32 texture_index, float32 scale]
    int32  terrain_texture_count
    cstr   terrain_texture_name * terrain_texture_count
    if terrain_texture_count > 0:
      int32  terrain_count
        int32  terrain_id, int32 terrain_texture_index
    [int32 zone_count, (int32 terrain_id, int32 zone_id) * zone_count]
    [int32 area_count, (int32 terrain_id, int32 area_id) * area_count]

A negative layer scale mirrors the sprite horizontally; 0 keeps the sprite's own size.
The reconstructed server source in ``Shared/GameMap.cpp`` describes four layers and
length-prefixed strings; the shipped files do not match it.
"""

from __future__ import annotations

import struct
from dataclasses import dataclass, field
from pathlib import Path

LAYER_COUNT = 3


class MapFormatError(ValueError):
    """Raised when a file does not follow the cell map layout."""


@dataclass(frozen=True)
class CellLayer:
    """One sprite placed on a cell layer."""

    texture: str
    scale: float


@dataclass(frozen=True)
class Cell:
    """A cell that carries flags or sprites."""

    cell_id: int
    flags: int
    layers: tuple[CellLayer | None, ...]


@dataclass
class CellMap:
    """Decoded content of one ``.map`` file."""

    size: int
    textures: list[str] = field(default_factory=list)
    cells: list[Cell] = field(default_factory=list)
    terrain_textures: list[str] = field(default_factory=list)
    terrains: dict[int, str] = field(default_factory=dict)
    zones: dict[int, int] = field(default_factory=dict)
    areas: dict[int, int] = field(default_factory=dict)


class _Reader:
    def __init__(self, data: bytes) -> None:
        self._data = data
        self._position = 0

    @property
    def at_end(self) -> bool:
        return self._position >= len(self._data)

    def _take(self, fmt: str) -> tuple:
        size = struct.calcsize(fmt)
        if self._position + size > len(self._data):
            raise MapFormatError(f"unexpected end of file at byte {self._position}")
        values = struct.unpack_from(fmt, self._data, self._position)
        self._position += size
        return values

    def int32(self) -> int:
        return self._take("<i")[0]

    def uint8(self) -> int:
        return self._take("<B")[0]

    def float32(self) -> float:
        return self._take("<f")[0]

    def count(self, what: str) -> int:
        value = self.int32()
        if value < 0 or value > len(self._data):
            raise MapFormatError(f"implausible {what} count {value} at byte {self._position - 4}")
        return value

    def cstring(self) -> str:
        end = self._data.find(b"\x00", self._position)
        if end < 0:
            raise MapFormatError(f"unterminated string at byte {self._position}")
        text = self._data[self._position:end].decode("latin-1")
        self._position = end + 1
        return text


def _read_pairs(reader: _Reader, what: str) -> dict[int, int]:
    pairs: dict[int, int] = {}
    for _ in range(reader.count(what)):
        key = reader.int32()
        pairs[key] = reader.int32()
    return pairs


def read_map(path: Path) -> CellMap:
    """Decode a cell map file."""
    reader = _Reader(Path(path).read_bytes())
    result = CellMap(size=reader.int32())
    if result.size <= 0:
        raise MapFormatError(f"{path}: map size {result.size}")

    result.textures = [reader.cstring() for _ in range(reader.count("texture"))]
    for _ in range(reader.count("cell")):
        cell_id = reader.int32()
        flags = reader.uint8()
        layers: list[CellLayer | None] = []
        for _ in range(LAYER_COUNT):
            if reader.uint8() == 0:
                layers.append(None)
                continue
            texture_index = reader.int32()
            scale = reader.float32()
            if not 0 <= texture_index < len(result.textures):
                raise MapFormatError(f"{path}: cell {cell_id} uses texture index {texture_index}")
            layers.append(CellLayer(result.textures[texture_index], scale))
        result.cells.append(Cell(cell_id, flags, tuple(layers)))

    result.terrain_textures = [reader.cstring() for _ in range(reader.count("terrain texture"))]
    # The terrain table only follows a non-empty terrain dictionary.
    terrain_count = reader.count("terrain") if result.terrain_textures else 0
    for _ in range(terrain_count):
        terrain_id = reader.int32()
        texture_index = reader.int32()
        if not 0 <= texture_index < len(result.terrain_textures):
            raise MapFormatError(f"{path}: terrain {terrain_id} uses texture index {texture_index}")
        result.terrains[terrain_id] = result.terrain_textures[texture_index]

    if not reader.at_end:
        result.zones = _read_pairs(reader, "zone")
    if not reader.at_end:
        result.areas = _read_pairs(reader, "area")
    if not reader.at_end:
        raise MapFormatError(f"{path}: trailing bytes after the area table")
    return result
