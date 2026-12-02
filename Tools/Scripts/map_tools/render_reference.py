"""Render a cell map region with Pillow, following the rules of the map format.

This is the visual reference for the Unity map prefabs: ground blocks first, then the
three cell layers back to front. Sprites are anchored by their hotspot at the cell
centre; sprites without a stored hotspot use the default (w/2, h/1.25).
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from PIL import Image

from map_file import LAYER_COUNT, CellMap, read_map
from sources import MAPS_FOLDER, index_images, load_hotspots

CELL_WIDTH = 64
CELL_HEIGHT = 32
TERRAIN_CELLS = 13
BACKGROUND = (20, 24, 24)


def screen_position(world_x: float, world_y: float) -> tuple[float, float]:
    """World to screen projection of the map format."""
    return (world_x - world_y) * CELL_WIDTH / 2, (world_x + world_y) * CELL_HEIGHT / 2


class SpriteSource:
    """Finds sprite images by file name and resolves their hotspots."""

    def __init__(self) -> None:
        self._paths = index_images()
        self._hotspots = load_hotspots()
        self._images: dict[str, Image.Image | None] = {}

    def image(self, name: str) -> Image.Image | None:
        if name not in self._images:
            path = self._paths.get(name.lower())
            self._images[name] = Image.open(path).convert("RGBA") if path else None
        return self._images[name]

    def hotspot(self, name: str, image: Image.Image) -> tuple[float, float]:
        stored = self._hotspots.get(name.lower())
        if stored:
            return stored
        return image.width // 2, int(image.height / 1.25)


def _paste(canvas: Image.Image, image: Image.Image, hotspot: tuple[float, float], scale: float,
           anchor: tuple[float, float]) -> None:
    size = abs(scale) if scale else 1.0
    if size != 1.0:
        image = image.resize((max(1, round(image.width * size)), max(1, round(image.height * size))),
                             Image.Resampling.BILINEAR)
    hot_x = hotspot[0] * size
    if scale < 0:
        image = image.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        hot_x = image.width - hot_x
    canvas.alpha_composite(image, (round(anchor[0] - hot_x), round(anchor[1] - hotspot[1] * size)))


def render(data: CellMap, sprites: SpriteSource, center: tuple[float, float], width: int, height: int,
           layers: set[int], show_flags: bool, background: tuple[int, int, int] = BACKGROUND) -> Image.Image:
    """Render the map area around a world position."""
    margin = 600
    canvas = Image.new("RGBA", (width + 2 * margin, height + 2 * margin), (*background, 255))
    center_x, center_y = screen_position(*center)
    origin = (margin + width / 2 - center_x, margin + height / 2 - center_y)

    def anchor(world_x: float, world_y: float) -> tuple[float, float]:
        x, y = screen_position(world_x, world_y)
        return origin[0] + x, origin[1] + y

    def visible(point: tuple[float, float]) -> bool:
        return -margin < point[0] - margin < width + margin and -margin < point[1] - margin < height + margin

    grid = data.size // TERRAIN_CELLS
    for terrain_id in sorted(data.terrains):
        block_x, block_y = terrain_id % grid, terrain_id // grid
        # A block is centred on its first cell: cell data and spawns line up with the ground that way.
        point = anchor(block_x * TERRAIN_CELLS + 0.5, block_y * TERRAIN_CELLS + 0.5)
        image = sprites.image(data.terrains[terrain_id])
        if image is not None and visible(point):
            _paste(canvas, image, sprites.hotspot(data.terrains[terrain_id], image), 0.0, point)

    cells = sorted(data.cells, key=lambda cell: (cell.cell_id // data.size + cell.cell_id % data.size, cell.cell_id))
    for layer_index in range(LAYER_COUNT):
        if layer_index not in layers:
            continue
        for cell in cells:
            layer = cell.layers[layer_index]
            if layer is None:
                continue
            point = anchor(cell.cell_id % data.size + 0.5, cell.cell_id // data.size + 0.5)
            image = sprites.image(layer.texture)
            if image is not None and visible(point):
                _paste(canvas, image, sprites.hotspot(layer.texture, image), layer.scale, point)

    if show_flags:
        marker = Image.new("RGBA", (9, 5), (0, 0, 0, 0))
        for cell in cells:
            if not cell.flags:
                continue
            point = anchor(cell.cell_id % data.size + 0.5, cell.cell_id // data.size + 0.5)
            if visible(point):
                marker.paste((255 if cell.flags & 0x20 else 0, 255 if cell.flags & 0x10 else 0,
                              255 if cell.flags & 0x40 else 0, 220), (0, 0, 9, 5))
                canvas.alpha_composite(marker, (round(point[0]) - 4, round(point[1]) - 2))

    return canvas.crop((margin, margin, margin + width, margin + height))


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("map", help="map name without extension")
    parser.add_argument("--center", type=float, nargs=2, metavar=("X", "Y"), required=True,
                        help="world position at the image centre, in cells")
    parser.add_argument("--size", type=int, nargs=2, metavar=("W", "H"), default=(1920, 1080))
    parser.add_argument("--layers", type=int, nargs="*", default=list(range(LAYER_COUNT)))
    parser.add_argument("--flags", action="store_true", help="mark flagged cells (red 0x20, green 0x10, blue 0x40)")
    parser.add_argument("--background", type=int, nargs=3, metavar=("R", "G", "B"), default=BACKGROUND)
    parser.add_argument("--output", type=Path, required=True)
    arguments = parser.parse_args()

    sprites = SpriteSource()
    data = read_map(MAPS_FOLDER / f"{arguments.map}.map")
    background = tuple(arguments.background)
    image = render(data, sprites, tuple(arguments.center), arguments.size[0], arguments.size[1],
                   set(arguments.layers), arguments.flags, background)
    arguments.output.parent.mkdir(parents=True, exist_ok=True)
    image.convert("RGB").save(arguments.output)
    # A pixel counts as uncovered when it is closer to the background than to any plausible ground colour.
    uncovered = sum(1 for pixel in image.convert("RGB").get_flattened_data()
                    if sum(abs(pixel[channel] - background[channel]) for channel in range(3)) < 24)
    print(f"wrote {arguments.output}; {uncovered / (image.width * image.height):.2%} of the pixels show the background")
    return 0


if __name__ == "__main__":
    sys.exit(main())
