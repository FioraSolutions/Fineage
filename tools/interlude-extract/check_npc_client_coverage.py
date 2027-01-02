#!/usr/bin/env python3
"""Per-npc_id client coverage: prefab, skin materials, and npc_icon_name.

Npcgrp.txt is what the client loads. This tool walks every ``npc_id`` row and reports whether
the mesh resolves to a Unity prefab, every ``texture_name`` slot has an actor material under
``Data/SysTextures``, and every non-``None`` ``npc_icon_name`` maps to a shipped Icon PNG
(see ``build_icon_index.py`` / ``_icon-index.txt``).

Committed artifacts (regenerate with ``--write``):

  scripts/npc-client-coverage.tsv           full per-npc_id report (no drift in CI)
  Docs/npc-client-coverage-summary.json   aggregate counts
  scripts/npc-client-coverage-baseline.txt  shrink-only backlog of npc_ids still missing coverage

CI (``--check``) fails when the report drifts, or when the current gap set does not match the
baseline exactly (new gap, or a gap that landed and was not removed from the baseline).

  python3 tools/interlude-extract/check_npc_client_coverage.py --check
  python3 tools/interlude-extract/check_npc_client_coverage.py --write
  python3 tools/interlude-extract/check_npc_client_coverage.py --self-test
"""
from __future__ import annotations

import argparse
import importlib.util
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
NPCGRP = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp.txt"
PREFAB_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/NpcPrefabIndex.json"
MISSING_MESH_ALLOWLIST = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/NpcPrefabIndex.missingMeshes.allowlist.json"
)
ICON_INDEX = REPO / "l2-unity/Assets/Resources/Data/SysTextures/Icon/_icon-index.txt"
TEXTURE_GAPS = REPO / "Docs/manifests/npc-textures-unresolved.txt"

DEFAULT_TSV = REPO / "scripts/npc-client-coverage.tsv"
DEFAULT_SUMMARY = REPO / "Docs/npc-client-coverage-summary.json"
DEFAULT_BASELINE = REPO / "scripts/npc-client-coverage-baseline.txt"

TSV_HEADER = (
    "npc_id\tmesh\tprefab_status\ttexture_status\ticon_name\ticon_status\t"
    "overall_status\tmissing_textures"
)

ID_RE = re.compile(r"npc_id=(\d+)")
MESH_RE = re.compile(r"mesh_name=\{\[\s*([^\]]+?)\s*\]\}|mesh_name=\[([^\]]+)\]")
ICON_RE = re.compile(r"npc_icon_name=\[([^\]]*)\]")
TEX_RE = re.compile(r"texture_name=\{(.*?)\}\t")


@dataclass(frozen=True, order=True)
class GapKey:
    npc_id: str
    gaps: str  # sorted comma-separated: icon,prefab,texture

    @property
    def baseline_line(self) -> str:
        return f"{self.npc_id}\t{self.gaps}"


@dataclass
class NpcRow:
    npc_id: str
    mesh: str
    textures: tuple[str, ...]
    icon_name: str
    prefab_status: str
    texture_status: str
    icon_status: str

    @property
    def gap_tags(self) -> tuple[str, ...]:
        tags: list[str] = []
        if self.prefab_status not in ("ok", "no_mesh"):
            tags.append("prefab")
        if self.texture_status != "ok":
            tags.append("texture")
        if self.icon_status != "ok":
            tags.append("icon")
        return tuple(tags)

    @property
    def overall_status(self) -> str:
        tags = self.gap_tags
        return "ok" if not tags else ",".join(tags)

    @property
    def missing_texture_list(self) -> str:
        if self.texture_status == "ok":
            return ""
        refs = [t for t in self.textures if t]
        return ";".join(refs) if refs else ""

    def tsv_line(self) -> str:
        return "\t".join(
            [
                self.npc_id,
                self.mesh,
                self.prefab_status,
                self.texture_status,
                self.icon_name,
                self.icon_status,
                self.overall_status,
                self.missing_texture_list,
            ]
        )


def load_icon_keys(path: Path = ICON_INDEX) -> set[str]:
    if not path.is_file():
        raise FileNotFoundError(f"icon index missing: {path}")
    keys: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if not line or line.startswith("!"):
            continue
        parts = line.split("\t")
        if len(parts) >= 2:
            keys.add(parts[1].strip())
    return keys


def load_texture_gap_manifest(path: Path = TEXTURE_GAPS) -> set[str]:
    names: set[str] = set()
    if not path.is_file():
        return names
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if line:
            names.add(line)
    return names


def load_prefab_entries(path: Path = PREFAB_INDEX) -> dict[str, str]:
    if not path.is_file():
        raise FileNotFoundError(f"prefab index missing: {path}")
    data = json.loads(path.read_text(encoding="utf-8"))
    return {row["mesh"]: row["path"] for row in data.get("entries", [])}


def load_missing_mesh_allowlist(path: Path = MISSING_MESH_ALLOWLIST) -> set[str]:
    if not path.is_file():
        return set()
    data = json.loads(path.read_text(encoding="utf-8"))
    meshes = data.get("meshes")
    if not isinstance(meshes, list):
        return set()
    return set(meshes)


def load_material_checker():
    spec = importlib.util.spec_from_file_location(
        "import_npc_materials", REPO / "tools/interlude/import_npc_materials.py"
    )
    mod = importlib.util.module_from_spec(spec)
    sys.modules["import_npc_materials"] = mod
    spec.loader.exec_module(mod)
    return mod


def icon_object_name(reference: str) -> str:
    reference = reference.strip()
    if "." in reference:
        return reference.rsplit(".", 1)[-1]
    return reference


def parse_npcgrp(path: Path) -> list[dict]:
    rows: list[dict] = []
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        nid = ID_RE.search(line)
        if not nid:
            continue
        mesh_match = MESH_RE.search(line)
        mesh = (mesh_match.group(1) or mesh_match.group(2) or "").strip() if mesh_match else ""
        icon_match = ICON_RE.search(line)
        icon = icon_match.group(1).strip() if icon_match else ""
        tex_match = TEX_RE.search(line)
        textures: list[str] = []
        if tex_match:
            textures = [x for x in re.findall(r"\[([^\]]+)\]", tex_match.group(1)) if x.lower() != "none"]
        rows.append(
            {
                "npc_id": nid.group(1),
                "mesh": mesh,
                "textures": tuple(textures),
                "icon_name": icon,
            }
        )
    return rows


def evaluate_rows(
  *,
    npcgrp: Path,
    prefab_entries: dict[str, str],
    missing_meshes: set[str],
    icon_keys: set[str],
    texture_gaps: set[str],
    has_material,
) -> list[NpcRow]:
    out: list[NpcRow] = []
    for raw in parse_npcgrp(npcgrp):
        mesh = raw["mesh"]
        if not mesh or mesh.lower() == "none":
            prefab_status = "no_mesh"
        elif mesh in prefab_entries:
            prefab_status = "ok"
        elif mesh in missing_meshes:
            prefab_status = "missing_prefab"
        else:
            prefab_status = "missing_prefab"

        missing_tex = [
            ref
            for ref in raw["textures"]
            if not has_material(ref) and ref not in texture_gaps
        ]
        texture_status = "ok" if not missing_tex else "missing_texture"

        icon_ref = raw["icon_name"]
        if not icon_ref or icon_ref.lower() == "none":
            icon_status = "ok"
        else:
            stem = icon_object_name(icon_ref).lower()
            icon_status = "ok" if stem in icon_keys else "missing_icon"

        out.append(
            NpcRow(
                npc_id=raw["npc_id"],
                mesh=mesh,
                textures=raw["textures"],
                icon_name=icon_ref,
                prefab_status=prefab_status,
                texture_status=texture_status,
                icon_status=icon_status,
            )
        )
    out.sort(key=lambda r: int(r.npc_id))
    return out


def gap_keys(rows: list[NpcRow]) -> set[GapKey]:
    keys: set[GapKey] = set()
    for row in rows:
        tags = row.gap_tags
        if tags:
            keys.add(GapKey(row.npc_id, ",".join(tags)))
    return keys


def build_summary(rows: list[NpcRow], gaps: set[GapKey]) -> dict:
    distinct_icons = sorted({r.icon_name for r in rows if r.icon_name and r.icon_name.lower() != "none"})
    prefab_ok = sum(1 for r in rows if r.prefab_status == "ok")
    return {
        "version": 1,
        "generator": "tools/interlude-extract/check_npc_client_coverage.py",
        "npc_row_count": len(rows),
        "fully_ok": sum(1 for r in rows if r.overall_status == "ok"),
        "gap_npc_count": len(gaps),
        "missing_prefab": sum(1 for r in rows if "prefab" in r.gap_tags),
        "missing_texture": sum(1 for r in rows if "texture" in r.gap_tags),
        "missing_icon": sum(1 for r in rows if "icon" in r.gap_tags),
        "prefab_resolved": prefab_ok,
        "distinct_npc_icon_name_count": len(distinct_icons),
        "distinct_npc_icon_names": distinct_icons,
    }


def render_tsv(rows: list[NpcRow]) -> str:
    lines = [TSV_HEADER, *(r.tsv_line() for r in rows)]
    return "\n".join(lines) + "\n"


def render_summary(summary: dict) -> str:
    return json.dumps(summary, indent=2, sort_keys=True) + "\n"


def load_baseline(path: Path) -> set[GapKey]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    rows: set[GapKey] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 2:
            raise ValueError(f"baseline line must be npc_id<TAB>gaps: {line!r}")
        rows.add(GapKey(parts[0], parts[1]))
    return rows


def check_against_baseline(baseline: set[GapKey], current: set[GapKey]) -> list[str]:
    errors: list[str] = []
    for key in sorted(current - baseline):
        errors.append(
            f"new missing npc coverage not in baseline (shrink-only list): npc_id={key.npc_id} gaps={key.gaps}"
        )
    for key in sorted(baseline - current):
        errors.append(
            f"baseline lists npc_id={key.npc_id} gaps={key.gaps} but scan is ok now — "
            f"remove its line from {DEFAULT_BASELINE.relative_to(REPO)}"
        )
    return errors


def scan(repo: Path = REPO) -> tuple[list[NpcRow], dict, set[GapKey]]:
    mat = load_material_checker()
    rows = evaluate_rows(
        npcgrp=repo / NPCGRP.relative_to(REPO),
        prefab_entries=load_prefab_entries(repo / PREFAB_INDEX.relative_to(REPO)),
        missing_meshes=load_missing_mesh_allowlist(repo / MISSING_MESH_ALLOWLIST.relative_to(REPO)),
        icon_keys=load_icon_keys(repo / ICON_INDEX.relative_to(REPO)),
        texture_gaps=load_texture_gap_manifest(repo / TEXTURE_GAPS.relative_to(REPO)),
        has_material=mat.has_material,
    )
    gaps = gap_keys(rows)
    summary = build_summary(rows, gaps)
    return rows, summary, gaps


def _run_self_test() -> None:
    import tempfile

    mat = load_material_checker()
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        npcgrp = root / "Npcgrp.txt"
        npcgrp.write_text(
            "npc_begin\tnpc_id=1\tmesh_name=[LineageMonsters.orc_m00]\t"
            "texture_name={[LineageMonstersTex.orc_t00];[LineageMonstersTex.orc_t01]}\t"
            "npc_icon_name=[icon.skill0001]\tx=1\n"
            "npc_begin\tnpc_id=2\tmesh_name=[LineageMonsters.nope_m00]\t"
            "texture_name={[LineageMonstersTex.nope_t00]}\t"
            "npc_icon_name=[None]\tx=1\n",
            encoding="utf-8",
        )
        rows = evaluate_rows(
            npcgrp=npcgrp,
            prefab_entries={"LineageMonsters.orc_m00": "Data/Animations/LineageMonsters/orc_m00/orc_m00"},
            missing_meshes={"LineageMonsters.nope_m00"},
            icon_keys={"skill0001"},
            texture_gaps=set(),
            has_material=lambda ref: ref.endswith("orc_t00"),
        )
        assert len(rows) == 2
        assert rows[0].overall_status == "texture"
        assert rows[1].overall_status == "prefab,texture"

    baseline = {GapKey("9", "prefab")}
    current = baseline | {GapKey("10", "icon")}
    assert any("new missing" in e for e in check_against_baseline(baseline, current))
    assert any("remove its line" in e for e in check_against_baseline(baseline, set()))

    rows2 = [
        NpcRow("1", "m", (), "None", "ok", "ok", "ok"),
        NpcRow("2", "m2", (), "None", "missing_prefab", "ok", "ok"),
    ]
    assert gap_keys(rows2) == {GapKey("2", "prefab")}
    text = render_tsv(rows2)
    assert text.startswith(TSV_HEADER)
    print("check_npc_client_coverage: self-test ok")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--tsv", type=Path, default=DEFAULT_TSV)
    parser.add_argument("--summary", type=Path, default=DEFAULT_SUMMARY)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true", help="fail on report drift or baseline mismatch")
    parser.add_argument("--write", action="store_true", help="rewrite committed report, summary, and baseline")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args(argv)

    if args.self_test:
        _run_self_test()
        return 0

    if not args.check and not args.write:
        parser.error("pass --check or --write or --self-test")

    rows, summary, gaps = scan()
    tsv_text = render_tsv(rows)
    summary_text = render_summary(summary)

    if args.write:
        args.tsv.parent.mkdir(parents=True, exist_ok=True)
        args.summary.parent.mkdir(parents=True, exist_ok=True)
        args.tsv.write_text(tsv_text, encoding="utf-8")
        args.summary.write_text(summary_text, encoding="utf-8")
        baseline_lines = [
            "# shrink-only npc_ids still missing prefab and/or texture and/or icon coverage",
            "# npc_id<TAB>gaps (comma-separated: icon,prefab,texture)",
        ]
        baseline_lines.extend(key.baseline_line for key in sorted(gaps))
        args.baseline.write_text("\n".join(baseline_lines) + "\n", encoding="utf-8")
        print(
            f"wrote {args.tsv.relative_to(REPO)} ({len(rows)} rows), "
            f"{args.summary.relative_to(REPO)}, baseline {len(gaps)} gaps"
        )
        return 0

    errors: list[str] = []
    if args.tsv.is_file():
        if args.tsv.read_text(encoding="utf-8") != tsv_text:
            errors.append(f"{args.tsv.relative_to(REPO)} is stale; run with --write")
    else:
        errors.append(f"{args.tsv.relative_to(REPO)} missing; run with --write")

    if args.summary.is_file():
        if args.summary.read_text(encoding="utf-8") != summary_text:
            errors.append(f"{args.summary.relative_to(REPO)} is stale; run with --write")
    else:
        errors.append(f"{args.summary.relative_to(REPO)} missing; run with --write")

    baseline = load_baseline(args.baseline)
    errors.extend(check_against_baseline(baseline, gaps))

    if errors:
        for err in errors:
            print("ERROR " + err, file=sys.stderr)
        print(
            f"check-npc-client-coverage: {len(errors)} problem(s); "
            f"{len(rows)} npc rows, {len(gaps)} with gaps",
            file=sys.stderr,
        )
        return 1

    print(
        f"check-npc-client-coverage: ok ({len(rows)} npc rows, {len(gaps)} baseline gaps, "
        f"{summary['fully_ok']} fully covered)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())