#!/usr/bin/env python3
"""Audit / patch effect materials where UC GetVelocityDirectionFrom != committed _PtvdMode."""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
EFFECTS = REPO / "l2-unity" / "Assets" / "Resources/Data/Effects"
BEGIN_OBJECT_RE = re.compile(
    r"^\s*Begin Object Class=(?P<class>\w+) Name=(?P<name>\w+)\s*$", re.IGNORECASE
)
PTVD_RE = re.compile(r"^\s*GetVelocityDirectionFrom=(?P<value>\S+)", re.IGNORECASE)
PTVD_LINE_RE = re.compile(
    r"^(?P<indent>\s*)- _PtvdMode:\s*(?P<val>\d+(?:\.\d+)?)\s*$",
    re.MULTILINE,
)
MAT_FLOAT_LIST_INDENT = "    "
MANIFEST_DEFAULT = (
    REPO
    / "l2-unity/Assets/Editor/EditModeTests/pr2932_ptvd_mat_paths.txt"
)
EMITTER_CLASSES = frozenset(
    {"SpriteEmitter", "MeshEmitter", "VertMeshEmitter", "BeamEmitter"}
)


def normalize_get_velocity_direction_from(value: str | None) -> str:
    if not value:
        return "PTVD_None"
    trimmed = value.strip().rstrip(",")
    table = {
        "0": "PTVD_None",
        "1": "PTVD_StartPositionAndOwner",
        "2": "PTVD_OwnerAndStartPosition",
        "3": "PTVD_AddRadial",
    }
    return table.get(trimmed, trimmed)


def expected_ptvd_mode(raw: str | None) -> float:
    name = normalize_get_velocity_direction_from(raw)
    if name == "PTVD_StartPositionAndOwner":
        return 1.0
    if name == "PTVD_OwnerAndStartPosition":
        return 2.0
    return 0.0


def parse_uc_emitters(text: str) -> list[dict]:
    emitters: list[dict] = []
    current: dict | None = None
    for line in text.splitlines():
        begin = BEGIN_OBJECT_RE.match(line)
        if begin:
            if current is not None:
                emitters.append(current)
            current = {
                "class": begin.group("class"),
                "name": begin.group("name"),
                "ptvd": None,
            }
            continue
        if current is None:
            continue
        if line.strip().startswith("End Object"):
            emitters.append(current)
            current = None
            continue
        m = PTVD_RE.match(line)
        if m:
            current["ptvd"] = m.group("value")
    if current is not None:
        emitters.append(current)
    return emitters


def mat_paths_for_emitter(uc_path: Path, emitter_name: str) -> list[Path]:
    uc_dir = uc_path.parent
    stem = uc_path.stem
    out: list[Path] = []
    for folder in (uc_dir / stem, uc_dir):
        exact = folder / f"{emitter_name}.mat"
        if exact.is_file():
            out.append(exact)
        if folder.is_dir():
            out.extend(sorted(folder.glob(f"{emitter_name}_sub*.mat")))
    return out


def mat_has_ptvd_property(mat_path: Path) -> bool:
    try:
        text = mat_path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return False
    return "_PtvdMode" in text


def read_ptvd_mode(mat_path: Path) -> float | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = PTVD_LINE_RE.search(text)
    if not m:
        return None
    return float(m.group("val"))


def ptvd_line_needs_patch(text: str, expected: float) -> bool:
    m = PTVD_LINE_RE.search(text)
    if not m:
        return expected > 0.5
    if abs(float(m.group("val")) - expected) > 1e-4:
        return True
    correct = f"{MAT_FLOAT_LIST_INDENT}- _PtvdMode: {expected:g}"
    return m.group(0) != correct


def patch_ptvd_mode(mat_path: Path, expected: float) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    if "_PtvdMode" not in text:
        return False
    replacement = f"{MAT_FLOAT_LIST_INDENT}- _PtvdMode: {expected:g}"

    def repl(_m: re.Match[str]) -> str:
        return replacement

    new_text, n = PTVD_LINE_RE.subn(repl, text, count=1)
    if n == 0:
        return False
    if new_text != text:
        mat_path.write_text(new_text, encoding="utf-8")
    return True


def asset_path_for(mat_path: Path) -> str:
    rel = mat_path.relative_to(REPO / "l2-unity").as_posix()
    return rel if rel.startswith("Assets/") else "Assets/" + rel.split("Assets/", 1)[-1]


def collect_mismatches() -> list[tuple[str, float, float | None]]:
    mismatches: list[tuple[str, float, float | None]] = []
    for uc_path in sorted(EFFECTS.rglob("*.uc")):
        emitters = parse_uc_emitters(uc_path.read_text(encoding="utf-8", errors="replace"))
        for em in emitters:
            if em["class"] not in EMITTER_CLASSES:
                continue
            exp = expected_ptvd_mode(em["ptvd"])
            if exp < 0.5:
                continue
            for mat_path in mat_paths_for_emitter(uc_path, em["name"]):
                if not mat_has_ptvd_property(mat_path):
                    continue
                text = mat_path.read_text(encoding="utf-8", errors="replace")
                if ptvd_line_needs_patch(text, exp):
                    got = read_ptvd_mode(mat_path)
                    mismatches.append((asset_path_for(mat_path), exp, got))
    seen: set[str] = set()
    unique: list[tuple[str, float, float | None]] = []
    for path, exp, got in sorted(mismatches):
        if path in seen:
            continue
        seen.add(path)
        unique.append((path, exp, got))
    return unique


def load_manifest_paths(manifest: Path) -> list[Path]:
    paths: list[Path] = []
    for line in manifest.read_text(encoding="utf-8").splitlines():
        trimmed = line.strip()
        if not trimmed or trimmed.startswith("#"):
            continue
        rel = trimmed.removeprefix("Assets/")
        paths.append(REPO / "l2-unity" / "Assets" / rel)
    return paths


def repair_manifest(manifest: Path) -> tuple[int, int]:
    patched = 0
    missing = 0
    for mat_path in load_manifest_paths(manifest):
        if not mat_path.is_file():
            missing += 1
            continue
        uc_path = resolve_uc_for_mat(mat_path)
        if uc_path is None:
            continue
        em_name = mat_emitter_stem(mat_path)
        exp = expected_ptvd_for(uc_path, em_name)
        if patch_ptvd_mode(mat_path, exp):
            patched += 1
    return patched, missing


def mat_emitter_stem(mat_path: Path) -> str:
    name = mat_path.stem
    sub = re.match(r"^(?P<base>.+)_sub\d+$", name)
    return sub.group("base") if sub else name


def resolve_uc_for_mat(mat_path: Path) -> Path | None:
    folder = mat_path.parent
    candidates = [folder.parent / f"{folder.name}.uc", folder / f"{folder.name}.uc"]
    for c in candidates:
        if c.is_file():
            return c
    uc_in_parent = folder.parent / f"{folder.parent.name}.uc"
    return uc_in_parent if uc_in_parent.is_file() else None


def expected_ptvd_for(uc_path: Path, emitter_name: str) -> float:
    for em in parse_uc_emitters(uc_path.read_text(encoding="utf-8", errors="replace")):
        if em["name"] == emitter_name:
            return expected_ptvd_mode(em["ptvd"])
    return 0.0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--write-manifest",
        type=Path,
        help="Write asset paths (one per line) for mismatched materials",
    )
    parser.add_argument(
        "--patch",
        action="store_true",
        help="Set _PtvdMode from UC GetVelocityDirectionFrom on mismatched mats",
    )
    parser.add_argument(
        "--repair-manifest",
        type=Path,
        nargs="?",
        const=MANIFEST_DEFAULT,
        help="Re-apply _PtvdMode from UC for every path in the manifest",
    )
    args = parser.parse_args()

    if args.repair_manifest is not None:
        patched, missing = repair_manifest(args.repair_manifest)
        if missing:
            print(f"Missing {missing} manifest paths", file=sys.stderr)
        print(f"Repaired _PtvdMode on {patched} materials", file=sys.stderr)
        if not args.write_manifest and not args.patch:
            return 1 if missing else 0

    mismatches = collect_mismatches()
    print(
        f"Materials needing _PtvdMode parity (UC GetVelocityDirectionFrom): {len(mismatches)}",
        file=sys.stderr,
    )

    if args.write_manifest:
        header = (
            "# PR C / Refs #2932: materials where UC GetVelocityDirectionFrom\n"
            "# was not reflected in committed _PtvdMode (MaterialConfigurator parity).\n"
        )
        lines = [m[0] for m in mismatches]
        args.write_manifest.write_text(header + "\n".join(lines) + "\n", encoding="utf-8")
        print(f"Wrote {len(lines)} paths to {args.write_manifest}", file=sys.stderr)

    if args.patch:
        patched = 0
        for asset_path, exp, _ in mismatches:
            disk = REPO / "l2-unity" / asset_path
            if patch_ptvd_mode(disk, exp):
                patched += 1
        print(f"Patched {patched} materials", file=sys.stderr)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())