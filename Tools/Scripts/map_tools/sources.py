"""Locations of the map sources inside the project, shared by the map tools."""

from __future__ import annotations

import json
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
MAPS_FOLDER = REPO / "Assets/StreamingAssets/maps"
HOTSPOTS_FILE = MAPS_FOLDER / "sprite_hotspots.json"
IMAGE_FOLDER = REPO / "Assets/Art/tiles"


def index_images() -> dict[str, Path]:
    """Map image paths by lower-case file name."""
    index: dict[str, Path] = {}
    for path in sorted(IMAGE_FOLDER.rglob("*.png")):
        index.setdefault(path.name.lower(), path)
    return index


def load_hotspots() -> dict[str, tuple[int, int]]:
    """Sprite pivots in pixels from the top left corner, by lower-case file name."""
    raw = json.loads(HOTSPOTS_FILE.read_text(encoding="utf-8"))
    return {name.lower(): (value[0], value[1]) for name, value in raw.items()}
