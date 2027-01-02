#!/usr/bin/env python3
"""Cross-tile import audit aggregator (Refs #1830).

Aggregates per-tile health across world/map import axes aligned with #1793 shared import
fixes:

* **terrain_meta** — TerrainInfo / Meta t3d presence for baked tile trees
* **sma_reconcile** — Meta t3d StaticMeshActor set vs official (.unr) dump
* **missing_sma_mesh** — StaticMeshActor mesh refs without imported FBX/Prefab on disk
* **missing_deco_mesh** — DecoLayer mesh refs without imported geometry on disk
* **material_texture** — default mesh slot shaders without props or committed .mat index
* **alpha_mip** — cutout (AlphaTest) diffuse textures with bad committed .meta mip guard

``scripts/world-tile-import-audit-baseline.txt`` is shrink-only. CI fails when:

* a current finding is not listed in the baseline (new regression on any tile), or
* a baseline line no longer applies (fix landed — remove the line).

  python3 scripts/audit_world_tiles.py --check
  python3 scripts/audit_world_tiles.py --report
  python3 scripts/audit_world_tiles.py --print-baseline
"""
from __future__ import annotations

import argparse
import importlib.util
import re
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"
MANIFEST = REPO / "l2-unity/Assets/Resources/Settings/TileStreamingManifest.asset"
STATIC_MESHES = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
L2_UNITY = REPO / "l2-unity"
DEFAULT_BASELINE = REPO / "scripts/world-tile-import-audit-baseline.txt"
SLOTS_TSV = L2_UNITY / "Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
COMMITTED_TSV = L2_UNITY / "Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
PROPS_INDEX = L2_UNITY / "Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
TEXTURE_INDEX = L2_UNITY / "Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"
TILE_LINE = re.compile(r"^\s*-\s*(\d+_\d+)\s*$")
TEXTURE_EXTS = (".png", ".tga", ".bmp", ".jpg")
MATERIAL_SHADER_CLASSES = frozenset({"Shader", "FinalBlend", "Combiner", "Modifier", "ColorModifier"})
MESH_FILTER = re.compile(r"^--- !u!33 &\d+\nMeshFilter:", re.MULTILINE)
DECO_STATIC_MESH = re.compile(r"StaticMesh=StaticMesh'([^']+)'")
_PROP_LINE = re.compile(r"^(\w+) = (.*)$", re.MULTILINE)
_TEXTURE_REF = re.compile(r"^Texture'([^']+)'$")

sys.path.insert(0, str(REPO / "scripts" / "lib"))
import meta_dump_resolver  # noqa: E402

from asset_import_policy import degenerate_mip_coverage, mip_alpha_reference  # noqa: E402


def _load_module(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = mod
    spec.loader.exec_module(mod)
    return mod


_reconcile = _load_module("reconcile_sma_actors", REPO / "tools/interlude-extract/reconcile_sma_actors.py")
_parity = _load_module("check_tile_staticmesh_parity", REPO / "scripts/check-tile-staticmesh-parity.py")
_deco_gap = _load_module(
    "check_terrain_deco_mesh_gap", REPO / "tools/interlude-extract/check_terrain_deco_mesh_gap.py"
)

AXIS_ORDER = (
    "terrain_meta",
    "sma_reconcile",
    "missing_sma_mesh",
    "missing_deco_mesh",
    "material_texture",
    "alpha_mip",
)


@dataclass(frozen=True, order=True)
class Finding:
    axis: str
    tile: str
    detail: str

    @property
    def baseline_line(self) -> str:
        return f"{self.axis}\t{self.tile}\t{self.detail}"


def load_shipped_tile_ids(manifest: Path = MANIFEST) -> set[str]:
    if not manifest.is_file():
        raise FileNotFoundError(f"TileStreamingManifest missing: {manifest}")
    tiles: set[str] = set()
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
            tiles.add(match.group(1))
            continue
        if line.strip() and not line.strip().startswith("#"):
            break
    if not tiles:
        raise RuntimeError(f"no prefabTileIds in {manifest}")
    return tiles


def load_baseline(path: Path) -> set[Finding]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    rows: set[Finding] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t", 2)
        if len(parts) != 3:
            raise ValueError(f"baseline line must be axis<TAB>tile<TAB>detail: {line!r}")
        axis, tile, detail = parts
        if axis not in AXIS_ORDER:
            raise ValueError(f"unknown axis {axis!r} in baseline line: {line!r}")
        rows.add(Finding(axis, tile, detail))
    return rows


def check_against_baseline(baseline: set[Finding], current: set[Finding]) -> list[str]:
    errors: list[str] = []
    for finding in sorted(current - baseline):
        errors.append(
            f"new import-audit finding not in shrink-only baseline: {finding.baseline_line}"
        )
    for finding in sorted(baseline - current):
        errors.append(
            f"baseline lists fixed finding — remove its line from "
            f"{DEFAULT_BASELINE.relative_to(REPO)}: {finding.baseline_line}"
        )
    return errors


def mesh_slot_key(mesh_ref: str) -> str:
    parts = mesh_ref.split(".")
    if len(parts) >= 2:
        return parts[0].lower() + "." + ".".join(parts[1:])
    return mesh_ref.lower()


def _load_committed_mats() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        out[(pkg.lower(), name.lower())] = asset.strip().replace("\\", "/")
    return out


def _load_props_paths() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6:
            continue
        package, name, _kind, _group, _root, resource_path = cells[:6]
        out[(package.lower(), name.lower())] = resource_path
    return out


def _load_texture_paths() -> dict[tuple[str, str], str]:
    """(package.lower(), name.lower()) -> resource_path under Assets/Resources."""
    out: dict[tuple[str, str], str] = {}
    for line in TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        name, package, resource_path = line.split("\t", 2)
        out[(package.lower(), name.lower())] = resource_path.strip().replace("\\", "/")
    return out


def _load_slots_by_mesh() -> dict[str, list[tuple[int, str, str]]]:
    """mesh_key -> [(slot_index, material_class, material_path)]."""
    grouped: dict[str, list[tuple[int, str, str]]] = defaultdict(list)
    for line in SLOTS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 8:
            continue
        mesh_q = mesh_slot_key(cells[0].strip())
        slot = int(cells[5])
        mat_class = cells[6].strip()
        ue_ref = cells[7].strip()
        grouped[mesh_q].append((slot, mat_class, ue_ref))
    for mesh_q in grouped:
        grouped[mesh_q].sort(key=lambda x: x[0])
    return grouped


def _parse_ue_ref(ue_ref: str) -> tuple[str, str] | None:
    if "." not in ue_ref:
        return None
    pkg, name = ue_ref.rsplit(".", 1)
    if not pkg or not name:
        return None
    return pkg.lower(), name.lower()


def _shader_resolved(
    pkg: str,
    short: str,
    *,
    committed: dict[tuple[str, str], str],
    props_paths: dict[tuple[str, str], str],
    tracked: set[str],
) -> bool:
    key = (pkg.lower(), short.lower())
    rel = committed.get(key)
    if rel and f"l2-unity/{rel}.mat" in tracked:
        return True
    res_path = props_paths.get(key)
    if res_path and f"l2-unity/Assets/Resources/{res_path}.txt" in tracked:
        return True
    return False


def _texture_resolved(
    pkg: str,
    short: str,
    *,
    texture_paths: dict[tuple[str, str], str],
    tracked: set[str],
) -> bool:
    res = texture_paths.get((pkg.lower(), short.lower()))
    if not res:
        return False
    prefix = f"l2-unity/Assets/Resources/{res}"
    return any(f"{prefix}{ext}" in tracked for ext in TEXTURE_EXTS)


def _read_preserve(text: str) -> int | None:
    m = re.search(r"^    mipMapsPreserveCoverage: (\d+)\s*$", text, re.MULTILINE)
    return int(m.group(1)) if m else None


def _preserves_coverage(reference: float) -> bool:
    return reference > 0.0


def _props_path_for(pkg: str, name: str, props_paths: dict[tuple[str, str], str]) -> Path | None:
    res = props_paths.get((pkg.lower(), name.lower()))
    if not res:
        return None
    path = L2_UNITY / "Assets/Resources" / f"{res}.txt"
    return path if path.is_file() else None


def _resolve_texture_ref(
    ref: str,
    *,
    texture_paths: dict[tuple[str, str], str],
) -> str | None:
    """Assets/Resources-relative path without extension, or None."""
    parts = ref.split(".")
    if len(parts) < 2:
        return None
    tex_pkg, tex_name = parts[0], parts[-1]
    return texture_paths.get((tex_pkg.lower(), tex_name.lower()))


def _cutout_textures_from_props(
    props_path: Path,
    *,
    texture_paths: dict[tuple[str, str], str],
) -> list[tuple[str, float]]:
    """(Assets/Resources-relative texture path, AlphaRef/255)."""
    fields: dict[str, str] = {}
    text = props_path.read_text(encoding="utf-8")
    for m in _PROP_LINE.finditer(text):
        fields[m.group(1)] = m.group(2).strip()
    if fields.get("AlphaTest") != "true":
        return []
    ref_text = fields.get("AlphaRef")
    if not ref_text or not ref_text.isdigit():
        return []
    reference = int(ref_text) / 255.0
    out: list[tuple[str, float]] = []
    for slot in ("Diffuse", "Opacity"):
        raw = fields.get(slot)
        if not raw:
            continue
        tm = _TEXTURE_REF.match(raw)
        if not tm:
            continue
        rel = _resolve_texture_ref(tm.group(1), texture_paths=texture_paths)
        if rel:
            out.append((rel, reference))
    return out


def _git_tracked_resources() -> set[str]:
    import subprocess

    out = subprocess.check_output(
        ["git", "ls-files", "l2-unity/Assets/Resources"],
        cwd=REPO,
        text=True,
    )
    return set(out.splitlines())


def _terrain_meta_findings(tile: str, shipped: set[str]) -> list[Finding]:
    findings: list[Finding] = []
    root = MAPS / tile
    if not root.is_dir():
        return findings
    terrain_prefab = root / "UnityTerrain" / f"{tile}.prefab"
    tile_prefab = root / f"{tile}.prefab"
    static_prefab = root / "StaticMeshes.prefab"
    terrain_info = root / "Meta" / "TerrainInfo0.txt"
    try:
        resolved = meta_dump_resolver.resolve(tile, str(MAPS))
    except meta_dump_resolver.MetaDumpConflict:
        findings.append(Finding("terrain_meta", tile, "meta placement dump conflict"))
        resolved = None
    t3d_present = bool(
        resolved and resolved.dump_path and Path(resolved.dump_path).is_file()
    )

    baked_surface = terrain_prefab.is_file() or tile_prefab.is_file()
    has_sma_tree = static_prefab.is_file() and static_prefab.stat().st_size > 200

    if baked_surface or has_sma_tree:
        if not t3d_present:
            findings.append(Finding("terrain_meta", tile, "missing Meta t3d"))
        if terrain_prefab.is_file() and not terrain_info.is_file():
            findings.append(Finding("terrain_meta", tile, "missing Meta/TerrainInfo0.txt"))

    if tile in shipped and not tile_prefab.is_file():
        findings.append(Finding("terrain_meta", tile, "missing tile prefab (TileStreamingManifest)"))

    if has_sma_tree:
        filters = len(MESH_FILTER.findall(static_prefab.read_text(encoding="utf-8", errors="replace")))
        if filters > 0 and not t3d_present:
            findings.append(Finding("terrain_meta", tile, "StaticMeshes.prefab without Meta t3d"))

    return findings


def _sma_reconcile_findings(tile: str) -> list[Finding]:
    findings: list[Finding] = []
    try:
        report = _reconcile.classify(tile)
    except SystemExit:
        return findings
    for actor in report["missing"]:
        findings.append(
            Finding("sma_reconcile", tile, f"missing-from-t3d:{actor.name}:{actor.mesh}")
        )
    for reason, block in report["foreign"]:
        mesh = block.get("mesh") or "?"
        findings.append(Finding("sma_reconcile", tile, f"{reason}:{block['name']}:{mesh}"))
    for block, actor in report["renamed"]:
        findings.append(
            Finding(
                "sma_reconcile",
                tile,
                f"renamed:{block['name']}->{actor.name}:{actor.mesh}",
            )
        )
    for block, actor in report["scale3d_drift"]:
        findings.append(
            Finding(
                "sma_reconcile",
                tile,
                f"scale3d-drift:{block['name']}:{actor.mesh}",
            )
        )
    return findings


def _missing_mesh_findings(
    tile: str,
    *,
    shipped: set[str],
    sma_keys_for_tile: list,
    deco_keys_for_tile: list,
) -> list[Finding]:
    findings: list[Finding] = []
    if tile in shipped:
        for key in sma_keys_for_tile:
            if not _parity.sma_mesh_on_disk(key.package, key.mesh_name, STATIC_MESHES):
                findings.append(Finding("missing_sma_mesh", tile, key.ue2_ref))
    for key in deco_keys_for_tile:
        if not _deco_gap.deco_mesh_on_disk(key.package, key.mesh_name, STATIC_MESHES):
            findings.append(Finding("missing_deco_mesh", tile, key.ue2_ref))
    return findings


def _material_texture_findings(
    tile: str,
    actors: list,
    *,
    slots_by_mesh: dict[str, list[tuple[int, str, str]]],
    committed: dict[tuple[str, str], str],
    props_paths: dict[tuple[str, str], str],
    texture_paths: dict[tuple[str, str], str],
    tracked: set[str],
) -> list[Finding]:
    findings: list[Finding] = []
    seen: set[tuple[str, int, str]] = set()
    for actor in actors:
        mesh_key = mesh_slot_key(actor.mesh_ref)
        rows = slots_by_mesh.get(mesh_key)
        if not rows:
            continue
        skin = dict(actor.skin_overrides)
        for slot, mat_class, ue_ref in rows:
            if slot in skin or mat_class == "None" or ue_ref == "None":
                continue
            parsed = _parse_ue_ref(ue_ref)
            if parsed is None:
                continue
            pkg, short = parsed
            dedupe = (mesh_key, slot, ue_ref)
            if dedupe in seen:
                continue
            seen.add(dedupe)
            ok = False
            if mat_class == "Texture":
                ok = _texture_resolved(pkg, short, texture_paths=texture_paths, tracked=tracked)
            elif mat_class in MATERIAL_SHADER_CLASSES:
                ok = _shader_resolved(
                    pkg, short, committed=committed, props_paths=props_paths, tracked=tracked
                )
            else:
                ok = _shader_resolved(
                    pkg, short, committed=committed, props_paths=props_paths, tracked=tracked
                ) or _texture_resolved(pkg, short, texture_paths=texture_paths, tracked=tracked)
            if ok:
                continue
            findings.append(
                Finding("material_texture", tile, f"{actor.mesh_ref}:slot{slot}:{mat_class}:{ue_ref}")
            )
    return findings


def _alpha_mip_findings(
    tile: str,
    actors: list,
    *,
    slots_by_mesh: dict[str, list[tuple[int, str, str]]],
    props_paths: dict[tuple[str, str], str],
    texture_paths: dict[tuple[str, str], str],
    tracked: set[str],
) -> list[Finding]:
    findings: list[Finding] = []
    checked_textures: set[str] = set()
    for actor in actors:
        mesh_key = mesh_slot_key(actor.mesh_ref)
        for _slot, mat_class, ue_ref in slots_by_mesh.get(mesh_key, ()):
            if mat_class == "None" or ue_ref == "None":
                continue
            parsed = _parse_ue_ref(ue_ref)
            if parsed is None:
                continue
            if mat_class == "Texture":
                continue
            props_path = _props_path_for(parsed[0], parsed[1], props_paths)
            if props_path is None:
                continue
            for rel_res, want_ref in _cutout_textures_from_props(
                props_path, texture_paths=texture_paths
            ):
                asset_key = f"Assets/Resources/{rel_res}".lower()
                if asset_key in checked_textures:
                    continue
                checked_textures.add(asset_key)
                prefix = f"l2-unity/Assets/Resources/{rel_res}"
                img_rel = next((p for ext in TEXTURE_EXTS if (p := f"{prefix}{ext}") in tracked), None)
                if img_rel is None:
                    findings.append(Finding("alpha_mip", tile, f"missing texture {asset_key}"))
                    continue
                meta_path = REPO / f"{img_rel}.meta"
                if not meta_path.is_file():
                    findings.append(Finding("alpha_mip", tile, f"missing meta for {asset_key}"))
                    continue
                text = meta_path.read_text(encoding="utf-8")
                meta_ref = mip_alpha_reference(text)
                if meta_ref is None:
                    findings.append(Finding("alpha_mip", tile, f"no alphaTestReferenceValue {asset_key}"))
                    continue
                if abs(meta_ref - want_ref) > 1e-5:
                    findings.append(
                        Finding(
                            "alpha_mip",
                            tile,
                            f"alphaTestReferenceValue {meta_ref} != {want_ref} {asset_key}",
                        )
                    )
                want_cov = 1 if _preserves_coverage(want_ref) else 0
                cov = _read_preserve(text)
                if cov != want_cov:
                    findings.append(
                        Finding(
                            "alpha_mip",
                            tile,
                            f"mipMapsPreserveCoverage {cov} expected {want_cov} {asset_key}",
                        )
                    )
                if degenerate_mip_coverage(text):
                    findings.append(Finding("alpha_mip", tile, f"degenerate mip coverage {asset_key}"))
    return findings


def collect_findings(
    tiles: list[str] | None = None,
    *,
    maps_root: Path = MAPS,
) -> set[Finding]:
    if tiles is None:
        tiles = meta_dump_resolver.committed_tiles(str(maps_root))
    shipped = load_shipped_tile_ids()

  # Per-tile SMA mesh keys from each tile's Meta t3d actors.
    sma_by_tile: dict[str, list] = defaultdict(list)
    for dump in meta_dump_resolver.resolve_all(str(maps_root)):
        if not dump.actors:
            continue
        t = dump.tile
        for actor in dump.actors:
            split = _parity.split_static_mesh_ref(actor.mesh_ref)
            if split is None:
                continue
            package, mesh_name = split
            sma_by_tile[t].append(_parity.SmaMeshKey(package, mesh_name, actor.mesh_ref))

    deco_by_tile: dict[str, list] = defaultdict(list)
    for tile in tiles:
        info0 = maps_root / tile / "Meta" / "TerrainInfo0.txt"
        if not info0.is_file():
            continue
        text = info0.read_text(encoding="utf-8", errors="replace")
        for match in DECO_STATIC_MESH.finditer(text):
            ue2_ref = match.group(1)
            split = _deco_gap.split_static_mesh_ref(ue2_ref)
            if split is None:
                continue
            package, mesh_name = split
            deco_by_tile[tile].append(_deco_gap.DecoMeshKey(package, mesh_name, ue2_ref))

    committed = _load_committed_mats()
    props_paths = _load_props_paths()
    texture_paths = _load_texture_paths()
    slots_by_mesh = _load_slots_by_mesh()
    tracked = _git_tracked_resources()

    out: set[Finding] = set()
    for tile in tiles:
        out.update(_terrain_meta_findings(tile, shipped))
        out.update(_sma_reconcile_findings(tile))
        out.update(
            _missing_mesh_findings(
                tile,
                shipped=shipped,
                sma_keys_for_tile=sma_by_tile.get(tile, []),
                deco_keys_for_tile=deco_by_tile.get(tile, []),
            )
        )
        try:
            dump = meta_dump_resolver.resolve(tile, str(maps_root))
        except meta_dump_resolver.MetaDumpConflict:
            continue
        actors = list(dump.actors)
        out.update(
            _material_texture_findings(
                tile,
                actors,
                slots_by_mesh=slots_by_mesh,
                committed=committed,
                props_paths=props_paths,
                texture_paths=texture_paths,
                tracked=tracked,
            )
        )
        out.update(
            _alpha_mip_findings(
                tile,
                actors,
                slots_by_mesh=slots_by_mesh,
                props_paths=props_paths,
                texture_paths=texture_paths,
                tracked=tracked,
            )
        )
    return out


def format_report(findings: set[Finding], tiles_scanned: int) -> str:
    by_tile: dict[str, Counter[str]] = defaultdict(Counter)
    for f in findings:
        by_tile[f.tile][f.axis] += 1
    lines = [
        f"world-tile-import-audit: {len(findings)} finding(s) across {len(by_tile)} tile(s) "
        f"({tiles_scanned} scanned)",
        "",
        "axis totals:",
    ]
    axis_totals = Counter(f.axis for f in findings)
    for axis in AXIS_ORDER:
        if axis_totals[axis]:
            lines.append(f"  {axis}: {axis_totals[axis]}")
    lines.append("")
    lines.append("per-tile (non-zero axes):")
    for tile in sorted(by_tile):
        parts = [f"{axis}={by_tile[tile][axis]}" for axis in AXIS_ORDER if by_tile[tile][axis]]
        lines.append(f"  {tile}: " + ", ".join(parts))
    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument(
        "--baseline",
        type=Path,
        default=DEFAULT_BASELINE,
        help="shrink-only finding backlog",
    )
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--report", action="store_true", help="print human-readable summary to stdout")
    parser.add_argument(
        "--print-baseline",
        action="store_true",
        help="print current findings as baseline lines (stdout)",
    )
    args = parser.parse_args(argv)

    tiles = meta_dump_resolver.committed_tiles(str(MAPS))
    current = collect_findings(tiles)

    if args.print_baseline:
        for finding in sorted(current):
            print(finding.baseline_line)
        return 0

    if args.report:
        print(format_report(current, len(tiles)))
        return 0

    if not args.check:
        parser.error("pass --check, --report, or --print-baseline")

    baseline = load_baseline(args.baseline)
    errors = check_against_baseline(baseline, current)
    if errors:
        for err in errors:
            print("ERROR " + err, file=sys.stderr)
        print(
            f"audit_world_tiles: baseline has {len(baseline)} entries, "
            f"currently {len(current)} finding(s) on {len(tiles)} tile(s)",
            file=sys.stderr,
        )
        return 1

    print(
        f"audit_world_tiles: ok ({len(baseline)} finding(s) on committed tiles, baseline matches)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())