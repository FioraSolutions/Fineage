"""Insert only MovableStaticMeshActor blocks into an existing l2_lobby.t3d (PR A3 scope)."""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from movable_static_mesh_bytes import movable_static_mesh_t3d_block  # noqa: E402
from rebuild_deco_layers import import_index, load_json  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
DEFAULT_DUMP = REPO / "l2-unity/docs/interlude-ref/world/env/Lobby.unr.json.gz"
DEFAULT_T3D = REPO / "l2-unity/Assets/Resources/Data/Maps/l2_lobby/Meta/l2_lobby.t3d"


def patch(t3d_path: Path, dump_path: Path) -> int:
    doc = load_json(dump_path)
    imps = import_index(doc)
    blocks: list[str] = []
    for export in doc.get("exports") or []:
        if export.get("class") != "MovableStaticMeshActor":
            continue
        block = movable_static_mesh_t3d_block(export, imps)
        if block:
            blocks.append(block)

    if len(blocks) != 9:
        print(f"ERROR expected 9 movable blocks, got {len(blocks)}", file=sys.stderr)
        return 1

    text = t3d_path.read_text(encoding="utf-8")
    for export in doc.get("exports") or []:
        if export.get("class") != "MovableStaticMeshActor":
            continue
        name = export.get("name")
        needle = f"Begin Actor Class=MovableStaticMeshActor Name={name}"
        if needle in text:
            continue
        if "End Map" not in text:
            print("ERROR t3d has no End Map", file=sys.stderr)
            return 1
        block = movable_static_mesh_t3d_block(export, imps)
        if not block:
            continue
        text = text.replace("End Map", block + "\nEnd Map", 1)

    t3d_path.write_text(text, encoding="utf-8")
    print(f"Patched {t3d_path} with {len(blocks)} MovableStaticMeshActor block(s)")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--t3d", type=Path, default=DEFAULT_T3D)
    ap.add_argument("--dump", type=Path, default=DEFAULT_DUMP)
    args = ap.parse_args()
    return patch(args.t3d, args.dump)


if __name__ == "__main__":
    raise SystemExit(main())