"""Original water material basenames from L2WaterMaterial.cs (single source)."""
from __future__ import annotations

import re
from functools import lru_cache
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
WATER_CS = (
    REPO_ROOT
    / "l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2WaterMaterial.cs"
)


@lru_cache(maxsize=1)
def known_water_material_names(*, case_insensitive_keys: bool = False) -> frozenset[str]:
    """Names in L2WaterMaterial.KnownWaterMaterials."""
    if not WATER_CS.is_file():
        raise FileNotFoundError(WATER_CS)
    text = WATER_CS.read_text(encoding="utf-8")
    block = re.search(
        r"KnownWaterMaterials\s*=\s*new HashSet<string>[^{]*\{(.*?)\};",
        text,
        re.DOTALL,
    )
    if not block:
        raise SystemExit("cannot find KnownWaterMaterials in " + str(WATER_CS))
    names = frozenset(re.findall(r'"([^"]+)"', block.group(1)))
    if not names:
        raise SystemExit("KnownWaterMaterials is empty in " + str(WATER_CS))
    if case_insensitive_keys:
        return frozenset(n.lower() for n in names)
    return names