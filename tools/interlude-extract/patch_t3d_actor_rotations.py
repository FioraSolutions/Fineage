#!/usr/bin/env python3
"""Patch StaticMeshActor Rotation / SwayRotationOrig in committed Meta t3d from the official map dump (#2095 PR2).

The Phase A generator used to write only SwayRotationOrig= filled from export Rotation. PR1 taught
the bake resolver to pick the field by bSwayObject; this tool restores both rotator properties on
actors where the retail dump differs so sway meshes keep SwayRotationOrig.

  python3 tools/interlude-extract/patch_t3d_actor_rotations.py --check
  python3 tools/interlude-extract/patch_t3d_actor_rotations.py --write --tile 21_21
"""
from __future__ import annotations

import argparse
import os
import re
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MAPS = os.path.join(REPO, "l2-unity", "Assets", "Resources", "Data", "Maps")
sys.path.insert(0, os.path.join(REPO, "scripts", "lib"))
sys.path.insert(0, os.path.join(REPO, "tools", "interlude-extract"))

import meta_dump_resolver as mdr  # noqa: E402
from reconcile_sma_actors import _dump_line, _rotator, official_exports  # noqa: E402

ACTOR_BLOCK = re.compile(
    r"(Begin Actor Class=StaticMeshActor Name=(\S+)\s*\n)(.*?)(\nEnd Actor)",
    re.S,
)
ROT_LINE = re.compile(r"^(\s*)(Rotation|SwayRotationOrig)=\([^)]*\)\s*$", re.M)
TOL = 4
RU = 65536


def _norm_delta(a: int, b: int) -> int:
    d = (a % RU) - (b % RU)
    if d > RU // 2:
        d -= RU
    if d < -RU // 2:
        d += RU
    return d


def _rot_props(export: dict) -> tuple[dict | None, dict | None]:
    rotation = sway = None
    for prop in export.get("properties") or []:
        if prop.get("name") == "Rotation" and prop.get("rotator"):
            rotation = prop
        elif prop.get("name") == "SwayRotationOrig" and prop.get("rotator"):
            sway = prop
    return rotation, sway


def _expected_lines(rotation: dict | None, sway: dict | None) -> list[str]:
    lines = []
    if rotation is not None:
        line = _dump_line(rotation, [])
        if line:
            lines.append(line)
    if sway is not None:
        line = _dump_line(sway, [])
        if line:
            lines.append(line)
    return lines


def _patch_body(body: str, expected: list[str]) -> tuple[str, bool]:
    if not expected:
        return body, False
    changed = False
    indent = "    "
    m_indent = re.search(r"^(\s*)StaticMesh=", body, re.M)
    if m_indent:
        indent = m_indent.group(1)

    for line in expected:
        key = line.split("=", 1)[0].strip()
        value = line.split("=", 1)[1]
        pat = re.compile(r"^(\s*%s)=\([^)]*\)\s*$" % re.escape(key), re.M)
        if pat.search(body):
            new_line = indent + key + "=" + value
            body, n = pat.subn(new_line, body, count=1)
            changed = changed or n > 0
            continue
        insert_at = re.search(r"^(\s*Location=\([^)]*\)\s*)$", body, re.M)
        if not insert_at:
            insert_at = re.search(r"^(\s*StaticMesh=StaticMesh'[^']*'\s*)$", body, re.M)
        new_line = indent + key + "=" + value
        if insert_at:
            pos = insert_at.end()
            body = body[:pos] + "\n" + new_line + body[pos:]
        else:
            body = new_line + "\n" + body
        changed = True
    return body, changed


def bake_yaw_mismatch(tile: str) -> list[tuple[str, int, int, int]]:
    mesh_sways = mdr.load_mesh_sway_flags()
    dump = mdr.resolve(tile, MAPS)
    if not dump.has_actors:
        return []
    exports = official_exports(tile)
    bad = []
    by_name = {a.name: a for a in dump.actors}
    for name, ex in exports.items():
        if name not in by_name:
            continue
        rot_p, sway_p = _rot_props(ex)
        mesh_ref = by_name[name].mesh_ref
        sways = mesh_sways.get(mesh_ref.lower(), False)

        def yaw(rotator: dict | None) -> int:
            if not rotator:
                return 0
            return int((rotator.get("rotator") or {}).get("yaw") or 0)

        exp = mdr.resolve_bake_rotator(
            sways,
            (0, yaw(rot_p), 0),
            ((0, yaw(sway_p), 0) if sway_p else None),
            rot_p is not None,
            sway_p is not None,
        )[1]
        act = by_name[name].yaw
        if abs(_norm_delta(act, exp)) > TOL:
            bad.append((name, act, exp, _norm_delta(act, exp)))
    return bad


def patch_tile(tile: str, write: bool) -> int:
    dump = mdr.resolve(tile, MAPS)
    path = dump.t3d_path
    if not path:
        return 0
    exports = official_exports(tile)
    text = open(path, encoding="utf-8").read()
    changed_blocks = 0

    def repl(match: re.Match) -> str:
        nonlocal changed_blocks
        name = match.group(2)
        body = match.group(3)
        if name not in exports:
            return match.group(0)
        rot_p, sway_p = _rot_props(exports[name])
        expected = _expected_lines(rot_p, sway_p)
        new_body, changed = _patch_body(body, expected)
        if changed:
            changed_blocks += 1
        return match.group(1) + new_body + match.group(4)

    new_text = ACTOR_BLOCK.sub(repl, text)
    if write and new_text != text:
        with open(path, "w", encoding="utf-8", newline="") as handle:
            handle.write(new_text)
        print("%s: patched rotation lines on %d StaticMeshActor block(s)" % (tile, changed_blocks))
    elif changed_blocks:
        print("%s: would patch %d StaticMeshActor block(s)" % (tile, changed_blocks))
    return changed_blocks


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tile", action="append", help="tile id (default: every committed map)")
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if not args.write and not args.check:
        args.check = True

    tiles = args.tile or mdr.committed_tiles(MAPS)
    failed = False
    for tile in tiles:
        bad = bake_yaw_mismatch(tile)
        if bad and args.check:
            failed = True
            print("%s: %d actor(s) bake yaw != official (tol %d)" % (tile, len(bad), TOL))
            for name, act, exp, delta in bad[:8]:
                print("  %s: t3d/resolver yaw=%s official=%s delta=%s" % (name, act, exp, delta))
            if len(bad) > 8:
                print("  ... and %d more" % (len(bad) - 8))
        if args.write:
            patch_tile(tile, write=True)

    if failed:
        print("\npatch_t3d_actor_rotations: run --write to patch Rotation/SwayRotationOrig from the official dump",
              file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())