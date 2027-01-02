#!/usr/bin/env python3
"""Copy official skillsound* waves into Resources (package-qualified when names collide).

Run after ExtractUaxWaves:
  java ... ExtractUaxWaves <client-root> .work/skill-waves skillsound.uax skillsound4.uax ...

Then:
  python3 tools/interlude-extract/build_official_skill_waves_table.py
  python3 tools/interlude-extract/import_official_skill_waves.py .work/skill-waves
"""
from __future__ import annotations

import csv
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
_EXTRACT = Path(__file__).resolve().parent
if str(_EXTRACT) not in sys.path:
    sys.path.insert(0, str(_EXTRACT))
from skill_sound_meta import ensure_folder_meta, write_audio_meta  # noqa: E402
SOUNDS_RES = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Sounds"
CATALOG = ROOT / "l2-unity" / "docs" / "interlude-ref" / "sounds" / "sound-catalog.tsv"
STREAM = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "official-waves.tsv"

def is_skill_package(package: str) -> bool:
    low = (package or "").lower()
    return low.startswith("skillsound") or (package or "").startswith("SkillSound")


def load_colliding_names() -> set[str]:
    by_name: dict[str, set[str]] = {}
    with CATALOG.open(encoding="utf-8", newline="") as f:
        for rec in csv.DictReader(f, delimiter="\t"):
            if not is_skill_package(rec["package"]):
                continue
            by_name.setdefault(rec["name"], set()).add(rec["wave_bytes"])
    return {name for name, waves in by_name.items() if len(waves) > 1}


def wave_path_in_table() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    with STREAM.open(encoding="utf-8", newline="") as f:
        for rec in csv.DictReader(f, delimiter="\t"):
            if not is_skill_package(rec.get("package", "")):
                continue
            key = (rec["package"].lower(), rec["name"].lower())
            out[key] = rec["resources_path"]
    return out


def find_extracted(extracted_root: Path, package: str, group: str, name: str) -> Path | None:
    logical = package.lower()
    pkg_dir = extracted_root / logical
    if not pkg_dir.is_dir():
        for p in extracted_root.iterdir():
            if p.is_dir() and p.name.lower() == logical:
                pkg_dir = p
                break
    candidates = []
    if group:
        for ext in (".wav", ".ogg"):
            candidates.append(pkg_dir / group / f"{name}{ext}")
    for ext in (".wav", ".ogg"):
        candidates.append(pkg_dir / f"{name}{ext}")
    for c in candidates:
        if c.is_file():
            return c
    if pkg_dir.is_dir():
        low = name.lower()
        group_low = (group or "").lower()
        for p in pkg_dir.rglob("*"):
            if p.suffix.lower() not in {".wav", ".ogg"}:
                continue
            if p.stem.lower() != low:
                continue
            if not group_low or p.parent.name.lower() == group_low or p.parent == pkg_dir:
                return p
    return None


def main() -> int:
    if len(sys.argv) < 2:
        print("Usage: import_official_skill_waves.py <extracted-root>", file=sys.stderr)
        return 2
    extracted = Path(sys.argv[1]).resolve()
    if not extracted.is_dir():
        print(f"missing extract root: {extracted}", file=sys.stderr)
        return 1
    if not STREAM.is_file():
        print("run build_official_skill_waves_table.py first", file=sys.stderr)
        return 1

    colliding = load_colliding_names()
    table = wave_path_in_table()
    copied = 0
    missing = []
    ensure_folder_meta(SOUNDS_RES / "SkillSound")

    with CATALOG.open(encoding="utf-8", newline="") as f:
        for rec in csv.DictReader(f, delimiter="\t"):
            if not is_skill_package(rec["package"]):
                continue
            package = rec["package"]
            name = rec["name"]
            group = rec.get("group") or ""
            src = find_extracted(extracted, package, group, name)
            if src is None:
                missing.append((package, group, name))
                continue

            res_path = table.get((package.lower(), name.lower()))
            if not res_path or not res_path.startswith("Data/Sounds/"):
                missing.append((package, group, name, "no-table"))
                continue
            rel = res_path[len("Data/Sounds/") :]
            dest = SOUNDS_RES / rel
            if dest.suffix.lower() not in {".wav", ".ogg"}:
                dest = dest.with_suffix(src.suffix)

            if name in colliding and package.lower() in res_path.lower().split("/"):
                pass  # package-qualified destination
            ensure_folder_meta(dest.parent)
            shutil.copy2(src, dest)
            write_audio_meta(dest)
            copied += 1

    print(f"copied={copied} missing_extract={len(missing)}")
    if missing:
        for row in missing[:40]:
            print(" MISSING", row)
    return 0 if not missing else 1


if __name__ == "__main__":
    raise SystemExit(main())