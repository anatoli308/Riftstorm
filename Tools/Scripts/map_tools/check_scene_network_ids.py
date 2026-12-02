"""Counts the in-scene network ids stored in a scene file: prefab overrides and plain components."""
import re
import sys
from collections import Counter
from pathlib import Path

text = Path(sys.argv[1] if len(sys.argv) > 1 else "Assets/Scenes/Game.unity").read_text(encoding="utf-8")
overrides = re.findall(r"propertyPath: GlobalObjectIdHash\s+value: (\d+)", text)
plain = re.findall(r"^  GlobalObjectIdHash: (\d+)", text, flags=re.MULTILINE)
values = Counter(overrides + plain)
duplicates = {value: count for value, count in values.items() if count > 1}
print(f"{len(overrides)} overrides, {len(plain)} plain, {len(values)} distinct, {len(duplicates)} duplicated values")
