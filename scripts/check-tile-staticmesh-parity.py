#!/usr/bin/env python3
"""StaticMeshActor mesh refs on shipped tiles vs Unity StaticMeshes assets (Refs #2813 PR1).

Every StaticMeshActor on a tile in ``TileStreamingManifest`` names a UE2 StaticMesh. Runtime and
bake load ``Resources/Data/StaticMeshes/<package>/<name>.fbx`` (or ``Prefab/<name>.prefab``) using
case-sensitive paths — same rule as ``L2TileStaticMeshAssetPreflight`` and deco gap guard.

``scripts/tile-staticmesh-missing-meshes-baseline.txt`` is the shrink-only backlog of mesh refs still
missing on ``dev``. CI fails when:

* a shipped tile references a mesh that is missing but not listed in the baseline (new gap), or
* a baseline entry is already on disk (import landed — remove the line; the list only shrinks).

  python3 scripts/check-tile-staticmesh-parity.py --check
  python3 scripts/check-tile-staticmesh-parity.py --print-missing
"""
from __future__ import annotations

import argparse
import os
import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
MANIFEST = REPO_ROOT / "l2-unity/Assets/Resources/Settings/TileStreamingManifest.asset"
STATIC_MESHES = REPO_ROOT / "l2-unity/Assets/Resources/Data/StaticMeshes"
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
DEFAULT_BASELINE = REPO_ROOT / "scripts/tile-staticmesh-missing-meshes-baseline.txt"
TILE_LINE = re.compile(r"^\s*-\s*(\d+_\d+)\s*$")

sys.path.insert(0, str(REPO_ROOT / "scripts" / "lib"))
import meta_dump_resolver  # noqa: E402


@dataclass(frozen=True, order=True)
class SmaMeshKey:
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
    """Same splitting as ``L2MetaDataUtils.TrySplitPackageAssetRef``."""
    if not ref or "None" in ref:
        return None
    parts = ref.split(".")
    if len(parts) < 2 or not parts[0]:
        return None
    if len(parts) == 2:
        return parts[0], parts[1]
    if len(parts) > 2 and parts[1] == "":
        return parts[0], "." + ".".join(parts[2:])
    if len(parts) > 2:
        return parts[0], parts[-1]
    return None


def sma_mesh_on_disk(package: str, mesh_name: str, root: Path = STATIC_MESHES) -> bool:
    """Case-sensitive: ``<pkg>/<name>.fbx`` or ``<pkg>/Prefab/<name>.prefab``."""
    folder = root / package
    if not folder.is_dir():
        return False
    want_fbx = f"{mesh_name}.fbx"
    if any(p.is_file() and p.name == want_fbx for p in folder.iterdir()):
        return True
    prefab_dir = folder / "Prefab"
    if not prefab_dir.is_dir():
        return False
    want_prefab = f"{mesh_name}.prefab"
    return any(p.is_file() and p.name == want_prefab for p in prefab_dir.iterdir())


def collect_sma_refs(
    tiles: list[str],
    maps_root: Path = MAPS,
) -> set[SmaMeshKey]:
    refs: set[SmaMeshKey] = set()
    maps_dir = str(maps_root)
    for tile in tiles:
        try:
            dump = meta_dump_resolver.resolve(tile, maps_dir)
        except meta_dump_resolver.MetaDumpConflict as ex:
            raise RuntimeError(f"{tile}: {ex}") from ex
        except FileNotFoundError:
            continue
        for actor in dump.actors:
            ue2_ref = actor.mesh_ref
            split = split_static_mesh_ref(ue2_ref)
            if split is None:
                continue
            package, mesh_name = split
            refs.add(SmaMeshKey(package, mesh_name, ue2_ref))
    return refs


def missing_sma_meshes(
    tiles: list[str] | None = None,
    *,
    maps_root: Path = MAPS,
    static_root: Path = STATIC_MESHES,
) -> set[SmaMeshKey]:
    tiles = tiles if tiles is not None else load_shipped_tile_ids()
    missing: set[SmaMeshKey] = set()
    for key in collect_sma_refs(tiles, maps_root):
        if not sma_mesh_on_disk(key.package, key.mesh_name, static_root):
            missing.add(key)
    return missing


def load_baseline(path: Path) -> set[SmaMeshKey]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    rows: set[SmaMeshKey] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 3:
            raise ValueError(f"baseline line must be package<TAB>mesh_name<TAB>ue2_ref: {line!r}")
        package, mesh_name, ue2_ref = parts
        rows.add(SmaMeshKey(package, mesh_name, ue2_ref))
    return rows


def check_against_baseline(
    baseline: set[SmaMeshKey],
    current_missing: set[SmaMeshKey],
) -> list[str]:
    errors: list[str] = []
    for key in sorted(current_missing - baseline):
        errors.append(
            f"new missing StaticMeshActor mesh not in baseline (shrink-only list): {key.ue2_ref} "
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


def self_test() -> None:
    import tempfile

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        pkg = root / "Giran_Village_S"
        pkg.mkdir(parents=True)
        assert not sma_mesh_on_disk("Giran_Village_S", "Giran_V_Plaza_Wall04", root)
        (pkg / "Giran_V_Plaza_Wall04.fbx").write_text("x")
        assert sma_mesh_on_disk("Giran_Village_S", "Giran_V_Plaza_Wall04", root)

    baseline = {
        SmaMeshKey("Giran_Village_S", "Giran_V_Plaza_Wall04", "Giran_Village_S.Giran_V_Plaza_Wall04"),
    }
    assert check_against_baseline(baseline, baseline) == []
    extra = baseline | {SmaMeshKey("Giran_Village_S", "OtherMesh", "Giran_Village_S.OtherMesh")}
    assert any("new missing" in e for e in check_against_baseline(baseline, extra))
    assert any("remove its line" in e for e in check_against_baseline(baseline, set()))


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument(
        "--baseline",
        type=Path,
        default=DEFAULT_BASELINE,
        help="shrink-only missing-mesh backlog (default: scripts/tile-staticmesh-missing-meshes-baseline.txt)",
    )
    parser.add_argument("--check", action="store_true")
    parser.add_argument(
        "--print-missing",
        action="store_true",
        help="print current missing mesh refs as baseline lines (stdout)",
    )
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args(argv)

    if args.self_test:
        self_test()
        print("ok")
        return 0

    missing = missing_sma_meshes()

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
            f"tile-staticmesh-parity: baseline has {len(baseline)} entries, "
            f"currently missing {len(missing)} (shipped tiles only)",
            file=sys.stderr,
        )
        return 1

    print(
        f"tile-staticmesh-parity: ok ({len(baseline)} missing SMA meshes on shipped tiles, baseline matches)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())