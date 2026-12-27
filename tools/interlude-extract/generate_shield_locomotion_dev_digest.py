#!/usr/bin/env python3
"""SHA256 per 1HS walk/run clip with Shield_L_Bone rotation stripped (parity vs origin/dev)."""
from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

from shield_anim_yaml import count_curve_trailers, digest_file

REPO = Path(__file__).resolve().parents[2]
FIXTURE = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json"
OUT = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-dev-non-shield-digest.json"


def asset_paths() -> list[str]:
    data = json.loads(FIXTURE.read_text())
    paths = []
    for body in data["bodies"]:
        for hold in body.get("gaits", {}).values():
            if hold.get("missing"):
                continue
            paths.append(hold["assetPath"])
    return sorted(set(paths))


def write_from_worktree() -> int:
    digests = {}
    curve_trailer_counts = {}
    for ap in asset_paths():
        full = REPO / "l2-unity" / ap  # assetPath is under l2-unity/Assets/...
        if not full.is_file():
            print("missing", full, file=sys.stderr)
            return 1
        key = ap.replace("\\", "/")
        text = full.read_text(encoding="utf-8", errors="replace")
        digests[key] = digest_file(full)
        curve_trailer_counts[key] = count_curve_trailers(text)
    OUT.write_text(
        json.dumps(
            {"clipCount": len(digests), "digests": digests, "curveTrailerCounts": curve_trailer_counts},
            indent=2,
        )
    )
    print("Wrote", OUT, len(digests))
    return 0


def write_from_git_dev() -> int:
    """Regenerate baseline from origin/dev (run before patching committed clips)."""
    from shield_anim_yaml import digest_excluding_shield_rotation

    digests = {}
    curve_trailer_counts = {}
    for ap in asset_paths():
        rel = "l2-unity/" + ap
        p = subprocess.run(
            ["git", "show", f"origin/dev:{rel}"],
            cwd=REPO,
            capture_output=True,
            text=True,
        )
        if p.returncode != 0:
            print("git show failed", rel, p.stderr, file=sys.stderr)
            return 1
        key = ap.replace("\\", "/")
        digests[key] = digest_excluding_shield_rotation(p.stdout)
        curve_trailer_counts[key] = count_curve_trailers(p.stdout)
    OUT.write_text(
        json.dumps(
            {"clipCount": len(digests), "digests": digests, "curveTrailerCounts": curve_trailer_counts},
            indent=2,
        )
    )
    print("Wrote dev baseline", OUT, len(digests))
    return 0


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--from-worktree":
        raise SystemExit(write_from_worktree())
    if len(sys.argv) > 1 and sys.argv[1] == "--from-git-dev":
        raise SystemExit(write_from_git_dev())
    # Default: origin/dev baseline (regenerate before patching committed clips).
    raise SystemExit(write_from_git_dev())