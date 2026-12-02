"""Compare a Unity capture of the imported map with the Pillow reference render.

Both images show the same map position at the original pixel scale. The script reports
the remaining difference and whether shifting one image by a few pixels would reduce it, which
would point at an anchor or coordinate error rather than at blending differences.
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageStat


def _mean_difference(first: Image.Image, second: Image.Image) -> float:
    return sum(ImageStat.Stat(ImageChops.difference(first, second)).mean) / 3


def _shifted_difference(reference: Image.Image, capture: Image.Image, dx: int, dy: int, border: int) -> float:
    width, height = reference.size
    box = (border, border, width - border, height - border)
    moved = capture.crop((border + dx, border + dy, width - border + dx, height - border + dy))
    return _mean_difference(reference.crop(box), moved)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("capture", type=Path)
    parser.add_argument("--search", type=int, default=12, help="largest pixel shift to try in each direction")
    parser.add_argument("--difference", type=Path, help="optional output image of the per-pixel difference")
    arguments = parser.parse_args()

    reference = Image.open(arguments.reference).convert("RGB")
    capture = Image.open(arguments.capture).convert("RGB")
    if reference.size != capture.size:
        print(f"size mismatch: reference {reference.size}, capture {capture.size}")
        return 1

    difference = ImageChops.difference(reference, capture)
    gray = difference.convert("L")
    histogram = gray.histogram()
    total = reference.width * reference.height
    print(f"mean absolute difference per channel: {_mean_difference(reference, capture):.2f} of 255")
    for threshold in (16, 48, 96):
        share = sum(histogram[threshold:]) / total
        print(f"pixels differing by more than {threshold}: {share:.2%}")

    small = (reference.width // 4, reference.height // 4)
    reference_small = reference.resize(small, Image.Resampling.BOX)
    capture_small = capture.resize(small, Image.Resampling.BOX)
    border = arguments.search // 4 + 1
    best = min(
        ((_shifted_difference(reference_small, capture_small, dx, dy, border), dx * 4, dy * 4)
         for dx in range(-border + 1, border) for dy in range(-border + 1, border)),
        key=lambda item: item[0],
    )
    unshifted = _shifted_difference(reference_small, capture_small, 0, 0, border)
    print(f"quarter-resolution difference unshifted {unshifted:.2f}, best {best[0]:.2f} at shift ({best[1]}, {best[2]}) px")

    if arguments.difference:
        arguments.difference.parent.mkdir(parents=True, exist_ok=True)
        difference.save(arguments.difference)
    return 0


if __name__ == "__main__":
    sys.exit(main())
