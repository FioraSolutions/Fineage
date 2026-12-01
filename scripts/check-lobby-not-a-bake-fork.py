#!/usr/bin/env python3
"""Fail CI when the tile bake pipeline grows a login-lobby fork.

The Lobby is an Interlude world package like ``maps/<tile>.unr``: it enters
``L2InterludeTileBakePipeline`` as a tile id and leaves through the same extract ->
compose -> save steps. A branch keyed on the lobby (``isLoginLobby``, ``if (tileId ==
"l2_lobby")``, a dedicated ``BakeLobby*`` step, or a per-map menu) is the exact shape this
guard exists to keep out: it would bake a second, hand-made lobby that drifts from the dump.

Scanned: the editor tile-bake code and the editor bake entry points. Not scanned: runtime
putting the baked lobby in a scene (``L2LoginVista``, scene loaders) -- reading a baked world
is the login's job, producing one is not.

A legitimately shared helper that mentions the tile resolves it through
``L2InterludeWorldTileCatalog``; that lives in ``Fineage.Domain/World`` and is not a fork.
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]

SCAN_ROOTS = (
    Path("l2-unity/Assets/Scripts/Tools"),
    Path("l2-unity/Assets/Editor/Terrain"),
)

# (regex, why). Each match is a login fork, not a style nit.
FORBIDDEN = (
    (
        re.compile(r"\bisLoginLobby\b|\bisLoginMap\b|\bisLobby\b"),
        "lobby flag: a tile is a world input, not a mode of the pipeline",
    ),
    (
        re.compile(r"\bBakeLobby\w*|\bBakeLogin\w*|\bFixLobby\w*|\bBakeLobbyTerrain\b"),
        "dedicated lobby bake step: the lobby must go through the shared tile steps",
    ),
    (
        re.compile(r"""\bif\s*\([^)\n]*["']l2_lobby["']"""),
        "tile-id branch: resolve the package through L2InterludeWorldTileCatalog instead",
    ),
    (
        re.compile(r"""\b(?:tileId|tile)\s*==\s*["']l2_lobby["']|\b(?:tileId|tile)\s*!=\s*["']l2_lobby["']"""),
        "tile-id comparison: the lobby is not a special case of the tile bake",
    ),
    (
        re.compile(r"""MenuItem\s*\([^)\n]*\bl2_lobby\b|MenuItem\s*\([^)\n]*\bLobby\b"""),
        "per-map menu: bake the tile selected in Shnok/0, never a hardcoded map",
    ),
)

ALLOW_MARKER = "lobby-fork-ok:"

# Shapes the guard must catch. If a pattern stops matching its sample the guard silently stopped
# working, so the self-test makes the guard itself testable in CI.
SELF_TEST_SAMPLES = (
    "bool isLoginLobby = tileId == L2InterludeWorldTileCatalog.LobbyTileId;",
    "if (isLoginLobby) BakeLobbyTerrain();",
    "static void BakeLobbyStaticMeshes() { }",
    "BakeLobbyDeco();",
    'if (tileId == "l2_lobby") { }',
    'if (tile.Id == "l2_lobby") { }',
    'if (tileId != "l2_lobby") return;',
    '[MenuItem("L2/Map/Bake l2_lobby DecoLayer To Instances")]',
    '[MenuItem("Shnok/Lobby/Generate")]',
)


def violations_in_text(text: str, source: str = "<sample>") -> list[str]:
    found: list[str] = []
    for lineno, line in enumerate(text.splitlines(), 1):
        if ALLOW_MARKER in line:
            continue
        for pattern, why in FORBIDDEN:
            if pattern.search(line):
                found.append(f"{source}:{lineno}: {why}\n    {line.strip()}")
    return found


def self_test() -> int:
    failures = [
        f"not caught: {sample}"
        for sample in SELF_TEST_SAMPLES
        if not violations_in_text(sample)
    ]
    # And it must not fire on shared code that legitimately handles every tile.
    clean = (
        "string tileId = L2InterludeTileBatchWindow.SelectedTileId;",
        "BakeDecoPrefab(L2InterludeMapPaths.TileAssetFolder(tileId) + \"/DecoLayer.prefab\");",
        "L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(tileId, root);",
        "// the lobby is a tile like any other",
    )
    failures += [
        f"false positive: {line}"
        for line in clean
        if violations_in_text(line)
    ]
    if failures:
        for failure in failures:
            print("check-lobby-not-a-bake-fork self-test: " + failure, file=sys.stderr)
        return 1
    print(f"check-lobby-not-a-bake-fork self-test OK ({len(SELF_TEST_SAMPLES)} samples)")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=REPO_ROOT)
    parser.add_argument("--self-test", action="store_true", help="verify the patterns themselves")
    args = parser.parse_args()
    if args.self_test:
        return self_test()

    root = args.root.resolve()

    violations: list[str] = []
    scanned = 0

    for rel in SCAN_ROOTS:
        base = root / rel
        if not base.is_dir():
            violations.append(f"{rel}: scan root missing")
            continue
        for path in sorted(base.rglob("*.cs")):
            scanned += 1
            violations.extend(
                violations_in_text(
                    path.read_text(encoding="utf-8", errors="replace"),
                    str(path.relative_to(root)),
                )
            )

    if violations:
        print("check-lobby-not-a-bake-fork: login fork(s) in the tile bake:", file=sys.stderr)
        for violation in violations:
            print("  " + violation, file=sys.stderr)
        print(
            "\nThe lobby is a normal world input. Add the behaviour to the shared pipeline "
            "(L2InterludeTileBakePipeline) for every tile, or classify the export as "
            "intentionally unsupported with a reason.",
            file=sys.stderr,
        )
        return 1

    print(f"lobby bake forks OK ({scanned} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
