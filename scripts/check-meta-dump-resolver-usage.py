#!/usr/bin/env python3
"""One Meta placement dump per tile (#2064): nothing builds its own path to a tile dump.

A tile describes its static mesh actors in ``Data/Maps/<tile>/Meta/<tile>.t3d`` and in
nothing else. Until #2064 three tiles also carried a Phase A ``StaticMeshActor.json``
sidecar; different tools read different files, so the sway TSV, ``world-export-report``
and the Unity bake could describe three different levels of the same tile (``17_25``:
984 JSON rows, 981 t3d actors, 986 official exports). The sidecar is retired and
``L2MetaDumpResolver`` / ``scripts/lib/meta_dump_resolver.py`` is the one place a path
is built.

This guard keeps the second read path from coming back. It fails when:

1. a ``Meta/StaticMeshActor.json`` exists anywhere under ``Data/Maps`` (the retired
   sidecar must not be recommitted);
2. a source file builds a ``Meta/<tile>.t3d`` (or sidecar) path itself instead of asking
   a resolver (allowlisted: the two resolvers, the reconciliation tool that owns the t3d
   actor set, and Unity path helpers that only report a missing file);
3. a tool reads the t3d with its own ad-hoc ``Begin Actor Class=StaticMeshActor`` parser
   outside the resolvers (``staticmesh_sway_actors.py`` used to keep one), unless the file
   is the render-parity diagnostic that never feeds a bake.

  python3 scripts/check-meta-dump-resolver-usage.py --self-test
  python3 scripts/check-meta-dump-resolver-usage.py
"""
from __future__ import annotations

import re
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CLIENT = ROOT / "l2-unity"
MAPS = CLIENT / "Assets" / "Resources" / "Data" / "Maps"
SCRIPTS = ROOT / "scripts"
L2_SCRIPTS = CLIENT / "Assets" / "Scripts"
EDITOR = CLIENT / "Assets" / "Editor"
TOOLS = ROOT / "tools"

LEGACY_SIDECAR = "StaticMeshActor.json"

# The two resolvers are the only code that may spell a Meta dump name.
RESOLVER_FILES = {
    ROOT / "l2-unity" / "Assets" / "Scripts" / "Fineage.Domain" / "World" / "L2MetaDumpResolver.cs",
    ROOT / "scripts" / "lib" / "meta_dump_resolver.py",
}

# Builds a Meta dump path on purpose, for a job the resolver does not model: only the writers
# that create the t3d from the client export, before a dump exists to resolve.
PATH_ALLOWED = {
    # The reconciliation tool repairs the t3d actor set a resolver handed out; it names the
    # file so a repair can be written back to exactly that path.
    ROOT / "tools" / "interlude-extract" / "reconcile_sma_actors.py",
    # Extraction writers: they create the Meta folder (t3d included) from the client export,
    # so there is no resolved dump to read yet.
    ROOT / "tools" / "interlude" / "prepare_interlude_tile.py",
    ROOT / "tools" / "interlude-extract" / "build_lobby_bake_meta.py",
    ROOT / "tools" / "interlude-extract" / "lobby_diffuse_closure.py",
    # This guard names the file it forbids.
    ROOT / "scripts" / "check-meta-dump-resolver-usage.py",
    # The resolver tests build a throwaway tile to prove the refusal; no repo dump is read.
    ROOT / "scripts" / "test_meta_dump_resolver.py",
    # The two resolvers themselves.
    ROOT / "l2-unity" / "Assets" / "Scripts" / "Fineage.Domain" / "World" / "L2MetaDumpResolver.cs",
    ROOT / "scripts" / "lib" / "meta_dump_resolver.py",
    # Placeholder-list diagnostics that count a fixed lobby tile's actors.
    ROOT / "tools" / "interlude-extract" / "check_lobby_camera_zone.py",
    # Vertex-light paint tool bound to one tile for a manual editor pass.
    ROOT / "l2-unity" / "Assets" / "Editor" / "L2World" / "L2StaticMeshVertexLightPaint.cs",
    # Unity path helper: the only editor/domain place a t3d path is spelled, and it goes
    # through the resolver.
    ROOT / "l2-unity" / "Assets" / "Scripts" / "Tools" / "Terrain" / "L2InterludeMapPaths.cs",
    # EditMode unit test writes a throwaway t3d under TemporaryCache (not a tile Meta dump).
    ROOT / "l2-unity" / "Assets" / "Editor" / "EditModeTests" / "MetaT3dSwayRotation2095EditModeTests.cs",
}

# Every consumer asks the resolver for the path it needs. A file that spells a t3d name itself
# is a second read path, which is the bug #2064 removed; there is no "OK with a comment"
# exemption, because a comment is not checked and the next edit keeps the raw path.

# A hand-written StaticMeshActor parser. The render-parity report keeps one to compare the
# official dump with whatever t3d it is handed; it writes markdown, never a bake input.
PARSER_ALLOWED = {
    ROOT / "tools" / "interlude-extract" / "build_render_parity.py",
    ROOT / "tools" / "interlude-extract" / "reconcile_sma_actors.py",
    ROOT / "tools" / "interlude-extract" / "patch_t3d_actor_rotations.py",
    # Extraction writers that emit the actor block itself.
    ROOT / "tools" / "interlude" / "prepare_interlude_tile.py",
    ROOT / "tools" / "interlude-extract" / "build_lobby_bake_meta.py",
    ROOT / "tools" / "interlude-extract" / "check_lobby_camera_zone.py",
    ROOT / "tools" / "interlude-extract" / "movable_static_mesh_bytes.py",
    ROOT / "tools" / "interlude-extract" / "patch_lobby_movable_t3d.py",
    # The editor/legacy bake parser that reads the t3d the paths helper resolved. It parses
    # the file it is handed; it does not choose which file that is.
    ROOT / "l2-unity" / "Assets" / "Scripts" / "Tools" / "Terrain" / "Parser" / "L2T3DInfoParser.cs",
    # Bake window diagnostics: counts actors in the t3d the paths helper resolved.
    ROOT / "l2-unity" / "Assets" / "Editor" / "Terrain" / "L2InterludeAutoBakeWindow.cs",
    ROOT / "scripts" / "check-meta-dump-resolver-usage.py",
    ROOT / "scripts" / "test_meta_dump_resolver.py",
    ROOT / "l2-unity" / "Assets" / "Scripts" / "Fineage.Domain" / "World" / "L2MetaDumpResolver.cs",
    ROOT / "scripts" / "lib" / "meta_dump_resolver.py",
    # EditMode unit test writes a throwaway t3d under TemporaryCache to exercise L2T3DInfoParser.
    ROOT / "l2-unity" / "Assets" / "Editor" / "EditModeTests" / "MetaT3dSwayRotation2095EditModeTests.cs",
    ROOT / "l2-unity" / "Assets" / "Editor" / "EditModeTests" / "L2StaticMeshRenderFlags1688EditModeTests.cs",
    ROOT / "l2-unity" / "Assets" / "Editor" / "EditModeTests" / "L2StaticMeshLod1692EditModeTests.cs",
    # Unit test fixture for meta_dump_resolver.parse_t3d_actors (Refs #1688).
    ROOT / "scripts" / "test_staticmesh_actor_render.py",
}

SOURCE_SUFFIXES = {".py", ".cs", ".sh"}

SKIP_DIRS = {
    ".git", "Library", "Temp", "Obj", "Logs", "node_modules", "__pycache__",
    "bin", "obj", ".work", "ref", "TestResults", "Tests", "client-domain.Tests",
}

# `.../Meta/<tile>.t3d` built by hand: a string template ending in ".t3d" or naming the
# sidecar, adjacent to a Meta path. Wide on purpose: a false positive means the author
# should ask the resolver, which is the point of the guard.
T3D_TEMPLATE = re.compile(r"""["'][^"']*\.t3d["']""")
SIDECAR_NAME = re.compile(r"""["']StaticMeshActor\.json["']""")
META_SEGMENT = re.compile(r"meta", re.IGNORECASE)

ACTOR_PARSER = re.compile(r"Begin Actor Class=StaticMeshActor")
ACTOR_PARSER_ALT = re.compile(r"Begin Actor.*StaticMeshActor")


def _label(path: Path) -> str:
    try:
        return str(path.relative_to(ROOT))
    except ValueError:
        return str(path)


def _iter_sources():
    for root in (SCRIPTS, L2_SCRIPTS, EDITOR, TOOLS):
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if path.suffix.lower() not in SOURCE_SUFFIXES or not path.is_file():
                continue
            if any(part in SKIP_DIRS for part in path.parts):
                continue
            yield path


def _stripped_lines(text: str):
    """(line number, line) with `//`, `#` and `*` comment-only lines removed."""
    for number, line in enumerate(text.splitlines(), 1):
        stripped = line.strip()
        if stripped.startswith("//") or stripped.startswith("#") or stripped.startswith("*"):
            continue
        yield number, line


def committed_sidecars(maps: Path) -> list[Path]:
    if not maps.is_dir():
        return []
    return sorted(path for path in maps.rglob(LEGACY_SIDECAR) if path.is_file())


def manual_path_sites(source: Path) -> list[str]:
    if source in RESOLVER_FILES or source in PATH_ALLOWED:
        return []
    try:
        text = source.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return []

    hits: list[str] = []
    for number, line in _stripped_lines(text):
        if not (T3D_TEMPLATE.search(line) or SIDECAR_NAME.search(line)):
            continue
        # The t3d name is only a read path when it sits next to a Meta path. A doc line or a
        # message string that merely mentions ".t3d" is not a way to open a file.
        if not META_SEGMENT.search(line) and "Meta" not in line:
            continue
        hits.append("%s:%d: %s" % (_label(source), number, line.strip()))
    return hits


def packaged_json_readers(source: Path) -> list[str]:
    """A `.json` file opened from a tile Meta folder by hand (not a resolver)."""
    if source in RESOLVER_FILES or source in PATH_ALLOWED:
        return []
    try:
        text = source.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return []

    hits: list[str] = []
    for number, line in _stripped_lines(text):
        if SIDECAR_NAME.search(line):
            hits.append("%s:%d: reads the retired %s: %s"
                        % (_label(source), number, LEGACY_SIDECAR, line.strip()))
    return hits


def ad_hoc_parsers(source: Path) -> list[str]:
    if source in PARSER_ALLOWED:
        return []
    try:
        text = source.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return []

    hits: list[str] = []
    for number, line in _stripped_lines(text):
        if ACTOR_PARSER.search(line) or ACTOR_PARSER_ALT.search(line):
            hits.append("%s:%d: hand-written StaticMeshActor parser: %s"
                        % (_label(source), number, line.strip()))
    return hits


def check(maps: Path = MAPS, sources=None) -> list[str]:
    errors: list[str] = []
    for sidecar in committed_sidecars(maps):
        errors.append("%s: the retired Meta placement sidecar is committed. A tile keeps one "
                      "dump (the t3d). Delete it and regenerate the reports (#2064)."
                      % _label(sidecar))

    for source in (sources if sources is not None else _iter_sources()):
        source = Path(source)
        if not source.is_file():
            continue
        errors.extend(manual_path_sites(source))
        errors.extend(packaged_json_readers(source))
        errors.extend(ad_hoc_parsers(source))
    return errors


def main() -> int:
    errors = check()
    if errors:
        print("meta dump resolver usage check failed (#2064):", file=sys.stderr)
        for error in errors:
            print("  - " + error, file=sys.stderr)
        print("every consumer must ask L2MetaDumpResolver / meta_dump_resolver which dump a "
              "tile carries; the t3d is the only placement dump.", file=sys.stderr)
        return 1
    print("meta dump resolver usage OK (#2064): one placement dump per tile.")
    return 0


class GuardSelfTest(unittest.TestCase):
    def test_detects_committed_sidecar(self):
        with tempfile.TemporaryDirectory() as tmp:
            maps = Path(tmp)
            tile = maps / "17_25" / "Meta"
            tile.mkdir(parents=True)
            (tile / LEGACY_SIDECAR).write_text("{}", encoding="utf-8")
            errors = check(maps=maps, sources=[])
            self.assertTrue(any("retired Meta placement sidecar" in e for e in errors), errors)

    def test_detects_manual_t3d_path(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp) / "tool.py"
            source.write_text('path = os.path.join(meta, tile + ".t3d")\n', encoding="utf-8")
            errors = check(maps=Path(tmp) / "none", sources=[source])
            self.assertTrue(any("manual" in e or ".t3d" in e for e in errors), errors)

    def test_detects_sidecar_reader(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp) / "tool.py"
            source.write_text('p = meta / "StaticMeshActor.json"\n', encoding="utf-8")
            errors = check(maps=Path(tmp) / "none", sources=[source])
            self.assertTrue(any("retired" in e for e in errors), errors)

    def test_detects_hand_written_actor_parser(self):
        with tempfile.TemporaryDirectory() as tmp:
            source = Path(tmp) / "tool.py"
            source.write_text('if line.startswith("Begin Actor Class=StaticMeshActor Name="):\n'
                              '    pass\n', encoding="utf-8")
            errors = check(maps=Path(tmp) / "none", sources=[source])
            self.assertTrue(any("hand-written StaticMeshActor parser" in e for e in errors), errors)

    def test_resolver_exempt(self):
        with tempfile.TemporaryDirectory() as tmp:
            maps = Path(tmp)
            source = ROOT / "scripts" / "lib" / "meta_dump_resolver.py"
            self.assertEqual(check(maps=maps, sources=[source]), [])


if __name__ == "__main__":
    if "--self-test" in sys.argv:
        sys.exit(0 if unittest.main(argv=[sys.argv[0]], exit=False).result.wasSuccessful() else 1)
    sys.exit(main())
