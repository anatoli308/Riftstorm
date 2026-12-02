"""Turn sprites drawn on an opaque black background into sprites with real alpha.

Some effect frames under Assets/Art/spells were authored for a blend mode that
hides black. Drawn with normal alpha blending they show as black squares. The
brightest colour channel becomes the alpha value and the colour is scaled up by
the same factor, so a frame looks the same over a dark background and adds the
same light when drawn additively. Empty 1x1 placeholder frames become fully
transparent.

Usage:
    python black_to_alpha.py            report only
    python black_to_alpha.py --apply    back up the originals and rewrite the files
"""

from __future__ import annotations

import argparse
import shutil
from collections import defaultdict
from pathlib import Path

from PIL import Image

PROJECT_ROOT = Path(__file__).resolve().parents[3]
ART_FOLDERS = (PROJECT_ROOT / "Assets" / "Art" / "spells", PROJECT_ROOT / "Assets" / "Art" / "spells2")
BACKUP_ROOT = PROJECT_ROOT / "backup_stuff" / "art_originals"

# A background corner counts as black up to this channel value (lightblue_portal1 uses 0,1,1).
BLACK_TOLERANCE = 8
# Alpha values below this are noise from the near-black background.
ALPHA_FLOOR = 8


def is_opaque_black(pixel: tuple[int, int, int, int]) -> bool:
    red, green, blue, alpha = pixel
    return alpha == 255 and max(red, green, blue) <= BLACK_TOLERANCE


def has_black_background(image: Image.Image) -> bool:
    """True when all four corners are opaque black."""
    width, height = image.size
    corners = ((0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1))
    return all(is_opaque_black(image.getpixel(corner)) for corner in corners)


def is_empty_placeholder(image: Image.Image) -> bool:
    return image.size == (1, 1) and image.getpixel((0, 0))[3] != 0


def black_to_alpha(image: Image.Image) -> Image.Image:
    """Use the brightest channel as alpha and rescale the colour to keep the emitted light."""
    pixels = image.load()
    result = Image.new("RGBA", image.size)
    target = result.load()
    width, height = image.size
    for y in range(height):
        for x in range(width):
            red, green, blue, _ = pixels[x, y]
            alpha = max(red, green, blue)
            if alpha < ALPHA_FLOOR:
                target[x, y] = (0, 0, 0, 0)
                continue
            target[x, y] = (red * 255 // alpha, green * 255 // alpha, blue * 255 // alpha, alpha)
    return result


def group_name(path: Path) -> str:
    """Animation name of a frame file: 'slash_002b_3.png' -> 'slash_002b'."""
    stem = path.stem
    head, _, tail = stem.rpartition("_")
    return head if tail.isdigit() and head else stem


def convert(path: Path, apply: bool) -> str | None:
    """Return the kind of fix a file needs, and write it when apply is set."""
    with Image.open(path) as source:
        image = source.convert("RGBA")

    if is_empty_placeholder(image):
        kind = "placeholder"
        fixed = Image.new("RGBA", (1, 1), (0, 0, 0, 0))
    elif image.size != (1, 1) and has_black_background(image):
        kind = "black background"
        fixed = black_to_alpha(image)
    else:
        return None

    if apply:
        backup = BACKUP_ROOT / path.parent.name / path.name
        if not backup.exists():
            backup.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, backup)
        fixed.save(path)
    return kind


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--apply", action="store_true", help="rewrite the files (originals are backed up)")
    arguments = parser.parse_args()

    groups: dict[tuple[str, str], int] = defaultdict(int)
    for folder in ART_FOLDERS:
        for path in sorted(folder.glob("*.png")):
            kind = convert(path, arguments.apply)
            if kind is not None:
                groups[(kind, f"{folder.name}/{group_name(path)}")] += 1

    for (kind, name), count in sorted(groups.items()):
        print(f"{kind:17} {name:40} {count:4} files")
    total = sum(groups.values())
    verb = "rewritten" if arguments.apply else "need a fix"
    print(f"{total} files {verb}" + ("" if not arguments.apply else f"; originals in {BACKUP_ROOT}"))


if __name__ == "__main__":
    main()
