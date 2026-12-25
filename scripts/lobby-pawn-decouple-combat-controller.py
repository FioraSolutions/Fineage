#!/usr/bin/env python3
"""Move combat override controllers off anim_user sources; wire them on User prefabs only."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ANIM_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Animations"

# relative anim source path -> combat override guid
OVERRIDE_GUID = {
    "Fighter/MFighter/MFighter_anim_user.prefab": "0a89e1bcf6c14b54d9fb8845023168fe",
    "Fighter/FFighter/FFighter_anim_user.prefab": "2bf9abd86e82510489f3c5806a692266",
    "Magic/MMagic/MMagic_anim_user.prefab": "faedd48500f032142acac97dcb6c6d78",
    "Magic/FMagic/FMagic_anim_user.prefab": "f3490ff0fae0dd44a92ed4ee023bd5e3",
    "Elf/MElf/Models/anim/MElf_anim_user.prefab": "a08d2bb20d68b4548af911625530d241",
    "Elf/FElf/Models/anim/FElf_anim_user.prefab": "c47a16efb041b9848aff74e5ad4b9439",
    "DarkElf/FDarkElf/FDarkElf_anim_user.prefab": "914f46bdfa894ec4e82d57c1c4eb03aa",
    "DarkElf/MDarkElf/Models/anim/MDarkElf_anim.prefab": "946ba2a22c44e784591952f656fbdf33",
    "Dwarf/MDwarf/Models/anim/MDwarf_anim_user.prefab": "654121a67cb0e274891da0e49c1261f4",
    "Dwarf/FDwarf/FDwarf_anim_user.prefab": "81b982baa31415d4d90ace9722181ecf",
    "Orc/MOrc/MOrc_anim_user.prefab": "1956695d9d6ae4233ac36eb8766d177e",
    "Orc/FOrc/FOrc_anim_user.prefab": "29e886a2d84ec4238b237dfe8bf43095",
    "Orc/MShaman/MShaman_anim_user.prefab": "7d89603fdf9944b85926572db2d47922",
    "Orc/FShaman/FShaman_anim_user.prefab": "12dfafd5faddb42d7ba2e8bddb50ae1f",
}

CONTROLLER_LINE = re.compile(
    r"  m_Controller: \{fileID: \d+, guid: [a-f0-9]{32}, type: \d+\}\n"
)
PAWN_OVERRIDE = re.compile(
    r"    - target: \{fileID: -?\d+, guid: [a-f0-9]{32}, type: 3\}\n"
    r"      propertyPath: m_Controller\n"
    r"      value: \n"
    r"      objectReference: \{fileID: 22100000, guid: [a-f0-9]{32}, type: 2\}\n"
)


def meta_guid(path: Path) -> str:
    m = re.search(r"guid: ([a-f0-9]{32})", path.with_suffix(path.suffix + ".meta").read_text())
    if not m:
        raise SystemExit(f"no meta guid: {path}")
    return m.group(1)


def animator_target_id(source_text: str) -> str:
    m = re.search(r"--- !u!95 &([^\n]+)\nAnimator:", source_text)
    if not m:
        raise SystemExit("animator block missing")
    return m.group(1)


def strip_sources() -> dict[str, tuple[str, str, str]]:
    """Returns nested prefab guid -> (animator_id, override_guid, rel)."""
    index: dict[str, tuple[str, str, str]] = {}
    for rel, override in OVERRIDE_GUID.items():
        path = ANIM_ROOT / rel
        text = path.read_text()
        anim_id = animator_target_id(text)
        if CONTROLLER_LINE.search(text):
            text = CONTROLLER_LINE.sub("  m_Controller: {fileID: 0}\n", text, count=1)
            path.write_text(text)
            print("stripped", rel)
        index[meta_guid(path)] = (anim_id, override, rel)
    return index


def strip_pawn_overrides() -> None:
    for pawn in ANIM_ROOT.rglob("Pawn_*.prefab"):
        text = pawn.read_text()
        new = PAWN_OVERRIDE.sub("", text)
        if new != text:
            pawn.write_text(new)
            print("pawn override removed", pawn.name)


def wire_user_prefab(path: Path, index: dict[str, tuple[str, str, str]]) -> None:
    text = path.read_text()
    if "PrefabInstance:" not in text:
        return
    changed = False
    for src_guid, (anim_id, override_guid, _rel) in index.items():
        marker = f"m_SourcePrefab: {{fileID: 100100000, guid: {src_guid}, type: 3}}"
        if marker not in text:
            continue
        if re.search(
            rf"target: \{{fileID: {re.escape(anim_id)}, guid: {src_guid}, type: 3\}}\n"
            r"      propertyPath: m_Controller",
            text,
        ):
            continue
        insert = (
            f"    - target: {{fileID: {anim_id}, guid: {src_guid}, type: 3}}\n"
            f"      propertyPath: m_Controller\n"
            f"      value: \n"
            f"      objectReference: {{fileID: 22100000, guid: {override_guid}, type: 2}}\n"
        )
        block_start = text.find(marker)
        mod_pos = text.rfind("    m_Modifications:\n", 0, block_start)
        if mod_pos < 0:
            continue
        insert_at = mod_pos + len("    m_Modifications:\n")
        text = text[:insert_at] + insert + text[insert_at:]
        changed = True
    if changed:
        path.write_text(text)
        print("user wired", path.relative_to(ANIM_ROOT))


def wire_users(index: dict[str, tuple[str, str, str]]) -> None:
    for path in sorted(ANIM_ROOT.rglob("User_*.prefab")):
        wire_user_prefab(path, index)
    for path in sorted(ANIM_ROOT.rglob("Player_*.prefab")):
        if path.name.startswith("Pawn_"):
            continue
        wire_user_prefab(path, index)


def verify(index: dict[str, tuple[str, str, str]]) -> int:
    """Non-Unity audit: pawns must not reference combat overrides; User/Player nests must."""
    combat_guids = set(OVERRIDE_GUID.values())
    errors: list[str] = []
    for pawn in ANIM_ROOT.rglob("Pawn_*.prefab"):
        text = pawn.read_text()
        for g in combat_guids:
            if g in text:
                errors.append(f"{pawn.relative_to(ANIM_ROOT)} still references combat override guid {g}")
    override_set = set(OVERRIDE_GUID.values())
    for path in sorted(ANIM_ROOT.rglob("User_*.prefab")):
        text = path.read_text()
        wired = any(g in text for g in override_set)
        if not wired:
            errors.append(f"{path.relative_to(ANIM_ROOT)} missing nested combat override assignment")
    if errors:
        for line in errors:
            print("VERIFY FAIL:", line, file=sys.stderr)
        return 1
    print(
        "verify OK: Pawn_* prefabs omit combat overrides; User_* prefabs wire nested overrides "
        "(Player_* combat wiring is asserted in LobbyPawnLightweightAnimatorEditModeTests via GetDependencies)"
    )
    return 0


def main() -> int:
    index = strip_sources()
    strip_pawn_overrides()
    wire_users(index)
    return verify(index)


if __name__ == "__main__":
    sys.exit(main())