#!/usr/bin/env python3
"""Terrain DecoLayer static meshes vs imported FBX on disk (shipped tiles only).

Every DecoLayer on a tile listed in ``TileStreamingManifest`` names a UE2 StaticMesh.
Runtime loads ``Resources/Data/StaticMeshes/<package>/<name>.fbx`` (or ``Prefab/<name>.prefab``)
using case-sensitive paths — same rule as ``L2DecoArchiveBakeCore.ResolveMeshResource`` and
``TerrainDecoGapExpectations.DecoMeshExists``.

``scripts/terrain-deco-missing-meshes-baseline.txt`` is the shrink-only backlog of meshes still
missing on ``origin/dev``. CI fails when:

* a shipped tile references a mesh that is missing but not listed in the baseline (new gap), or
* a baseline entry is already on disk (import landed — remove the line; the list only shrinks).

  python3 tools/interlude-extract/check_terrain_deco_mesh_gap.py --check
  python3 tools/interlude-extract/check_terrain_deco_mesh_gap.py --print-missing
"""
from __future__ import annotations

import argparse
import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
MANIFEST = REPO_ROOT / "l2-unity/Assets/Resources/Settings/TileStreamingManifest.asset"
STATIC_MESHES = REPO_ROOT / "l2-unity/Assets/Resources/Data/StaticMeshes"
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
DEFAULT_BASELINE = REPO_ROOT / "scripts/terrain-deco-missing-meshes-baseline.txt"

DECO_STATIC_MESH = re.compile(r"StaticMesh=StaticMesh'([^']+)'")
TILE_LINE = re.compile(r"^\s*-\s*(\d+_\d+)\s*$")


@dataclass(frozen=True, order=True)
class DecoMeshKey:
    package: str
    mesh_name: str
    ue2_ref: str

    @property
    def baseline_line(self) -> str:
        return f"{self.package}\t{self.mesh_name}\t{self.ue2_ref}"


def load_shipped_tile_ids(manifest: Path = MANIFEST) -> list[str]:
    if not manifest.is_file():
        raise FileNotFoundError(f"TileStreamingManifest missing: {manifest}")
    tiles: list[str] = []
    in_list = False
    for raw in manifest.read_text(encoding="utf-8").splitlines():
        line = raw.rstrip("\n")
        if line.strip().startswith("prefabTileIds:"):
            in_list = True
            continue
        if not in_list:
            continue
        match = TILE_LINE.match(line)
        if match:
            tiles.append(match.group(1))
            continue
        if line.strip() and not line.strip().startswith("#"):
            break
    if not tiles:
        raise RuntimeError(f"no prefabTileIds in {manifest}")
    return tiles


def split_static_mesh_ref(ref: str) -> tuple[str, str] | None:
    """Same splitting as ``L2DecoTextureRefs.SplitPackageRef`` / TerrainInfo parser."""
    if not ref or "None" in ref:
        return None
    parts = ref.split(".")
    if len(parts) == 2:
        return parts[0], parts[1]
    if len(parts) > 2:
        return parts[0], parts[2]
    return None


def deco_mesh_on_disk(package: str, mesh_name: str, root: Path = STATIC_MESHES) -> bool:
    """Case-sensitive: ``<pkg>/<name>.fbx`` or ``<pkg>/Prefab/<name>.prefab``."""
    folder = root / package
    if not folder.is_dir():
        return False
    fbx_name = f"{mesh_name}.fbx"
    prefab_name = f"{mesh_name}.prefab"
    # Exact basename match: case-insensitive volumes still report true for .is_file() on wrong extension case.
    for entry in folder.iterdir():
        if entry.is_file() and entry.name == fbx_name:
            return True
    prefab_dir = folder / "Prefab"
    if prefab_dir.is_dir():
        for entry in prefab_dir.iterdir():
            if entry.is_file() and entry.name == prefab_name:
                return True
    return False


def collect_deco_refs(tiles: list[str], maps_root: Path = MAPS) -> set[DecoMeshKey]:
    refs: set[DecoMeshKey] = set()
    for tile in tiles:
        info0 = maps_root / tile / "Meta" / "TerrainInfo0.txt"
        if not info0.is_file():
            continue
        text = info0.read_text(encoding="utf-8", errors="replace")
        for match in DECO_STATIC_MESH.finditer(text):
            ue2_ref = match.group(1)
            split = split_static_mesh_ref(ue2_ref)
            if split is None:
                continue
            package, mesh_name = split
            refs.add(DecoMeshKey(package, mesh_name, ue2_ref))
    return refs


def missing_deco_meshes(
    tiles: list[str] | None = None,
    *,
    maps_root: Path = MAPS,
    static_root: Path = STATIC_MESHES,
) -> set[DecoMeshKey]:
    tiles = tiles if tiles is not None else load_shipped_tile_ids()
    missing: set[DecoMeshKey] = set()
    for key in collect_deco_refs(tiles, maps_root):
        if not deco_mesh_on_disk(key.package, key.mesh_name, static_root):
            missing.add(key)
    return missing


def load_baseline(path: Path) -> set[DecoMeshKey]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    rows: set[DecoMeshKey] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 3:
            raise ValueError(f"baseline line must be package<TAB>mesh_name<TAB>ue2_ref: {line!r}")
        package, mesh_name, ue2_ref = parts
        rows.add(DecoMeshKey(package, mesh_name, ue2_ref))
    return rows


def check_against_baseline(
    baseline: set[DecoMeshKey],
    current_missing: set[DecoMeshKey],
) -> list[str]:
    errors: list[str] = []
    for key in sorted(current_missing - baseline):
        errors.append(
            f"new missing deco mesh not in baseline (shrink-only list): {key.ue2_ref} "
            f"(want {STATIC_MESHES.relative_to(REPO_ROOT)}/{key.package}/{key.mesh_name}.fbx)"
        )
    for key in sorted(baseline - current_missing):
        errors.append(
            f"baseline lists {key.ue2_ref} but "
            f"{STATIC_MESHES.relative_to(REPO_ROOT)}/{key.package}/{key.mesh_name}.fbx "
            f"(or Prefab/{key.mesh_name}.prefab) is on disk — remove its line from "
            f"{DEFAULT_BASELINE.relative_to(REPO_ROOT)}"
        )
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument(
        "--baseline",
        type=Path,
        default=DEFAULT_BASELINE,
        help="shrink-only missing-mesh backlog (default: scripts/terrain-deco-missing-meshes-baseline.txt)",
    )
    parser.add_argument(
        "--check",
        action="store_true",
        help="fail when current missing set does not match the baseline exactly",
    )
    parser.add_argument(
        "--print-missing",
        action="store_true",
        help="print current missing meshes as baseline lines (stdout)",
    )
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args(argv)

    if args.self_test:
        _run_self_test()
        return 0

    missing = missing_deco_meshes()

    if args.print_missing:
        for key in sorted(missing):
            print(key.baseline_line)
        return 0

    if not args.check:
        parser.error("pass --check or --print-missing or --self-test")

    baseline = load_baseline(args.baseline)
    errors = check_against_baseline(baseline, missing)
    if errors:
        for err in errors:
            print("ERROR " + err, file=sys.stderr)
        print(
            f"terrain-deco-mesh-gap: baseline has {len(baseline)} entries, "
            f"currently missing {len(missing)} (shipped tiles only)",
            file=sys.stderr,
        )
        return 1

    print(
        f"terrain-deco-mesh-gap: ok ({len(baseline)} missing deco meshes on shipped tiles, baseline matches)"
    )
    return 0


def _run_self_test() -> None:
    import tempfile

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        pkg = root / "field_deco_S"
        pkg.mkdir(parents=True)
        (pkg / "dion_grass012.FBX").write_text("x")
        assert not deco_mesh_on_disk("field_deco_S", "dion_grass012", root)
        (pkg / "dion_grass012.FBX").unlink()
        (pkg / "dion_grass012.fbx").write_text("x")
        assert deco_mesh_on_disk("field_deco_S", "dion_grass012", root)

    baseline = {DecoMeshKey("field_deco_S", "dion_grass012", "field_deco_S.dion_giran_grass.dion_grass012")}
    assert check_against_baseline(baseline, baseline) == []

    extra = baseline | {DecoMeshKey("field_deco_S", "dion_grass009", "field_deco_S.dion_giran_grass.dion_grass009")}
    assert any("new missing" in e for e in check_against_baseline(baseline, extra))

    assert any("remove its line" in e for e in check_against_baseline(baseline, set()))

    split = split_static_mesh_ref("field_deco_S.dion_giran_grass.dion_grass012")
    assert split == ("field_deco_S", "dion_grass012")
    print("check_terrain_deco_mesh_gap: self-test ok")


if __name__ == "__main__":
    raise SystemExit(main())