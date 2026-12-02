"""Print what the cell map (``.map``) files contain and which sprites are available."""

from __future__ import annotations

import argparse
import sys
from collections import Counter
from pathlib import Path

from map_file import LAYER_COUNT, CellMap, read_map
from sources import MAPS_FOLDER, index_images, load_hotspots


def _describe(name: str, data: CellMap, images: dict[str, Path], hotspots: dict[str, object]) -> None:
    layer_use = [Counter() for _ in range(LAYER_COUNT)]
    scales = Counter()
    flags = Counter()
    for cell in data.cells:
        flags[cell.flags] += 1
        for index, layer in enumerate(cell.layers):
            if layer is not None:
                layer_use[index][layer.texture] += 1
                scales[round(layer.scale, 3)] += 1

    used = {texture for counter in layer_use for texture in counter}
    used_terrain = set(data.terrains.values())
    missing = sorted(texture for texture in used | used_terrain if texture.lower() not in images)
    without_hotspot = sorted(texture for texture in used if texture.lower() not in hotspots)
    terrain_ids = sorted(set(data.terrains) | set(data.zones) | set(data.areas))

    print(f"== {name}: {data.size}x{data.size} cells")
    print(f"   cells with data {len(data.cells)}, flags {dict(sorted(flags.items()))}")
    for index, counter in enumerate(layer_use):
        print(f"   layer {index}: {sum(counter.values())} sprites, {len(counter)} textures,"
              f" top {counter.most_common(4)}")
    print(f"   scales {scales.most_common(8)}")
    print(f"   terrains {len(data.terrains)} (ids {terrain_ids[:1]}..{terrain_ids[-1:]}),"
          f" textures {Counter(data.terrains.values()).most_common(6)}")
    print(f"   zones {len(data.zones)} {Counter(data.zones.values()).most_common(8)}")
    print(f"   areas {len(data.areas)} {Counter(data.areas.values()).most_common(8)}")
    print(f"   textures used {len(used)} + terrain {len(used_terrain)}; missing image {len(missing)} {missing[:8]}")
    print(f"   used cell textures without hotspot {len(without_hotspot)} {without_hotspot[:8]}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("maps", nargs="*", help="map names without extension; default: all")
    arguments = parser.parse_args()

    images = index_images()
    hotspots = load_hotspots()
    print(f"{len(images)} images indexed, {len(hotspots)} hotspots")
    names = arguments.maps or sorted(path.stem for path in MAPS_FOLDER.glob("*.map"))
    for name in names:
        _describe(name, read_map(MAPS_FOLDER / f"{name}.map"), images, hotspots)
    return 0


if __name__ == "__main__":
    sys.exit(main())
