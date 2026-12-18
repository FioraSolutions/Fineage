#!/usr/bin/env python3
"""Guard: PSK/PSKX meshes enter the client through ONE importer.

The shared path is Blender + io_import_scene_unreal_psa_psk_280.py driven by
l2-unity/Assets/Editor/L2EffectGenerator/Blender/psk_to_fbx.py (effects: default mode,
screen-space decos in UU such as the quest mark e_mark_m00: ue_units mode).

Two older PSK chunk readers predate this guard and are frozen here (listed in LEGACY);
they must shrink, never grow. Any other tracked source file that parses PSK chunk ids
(PNTS0000 / VTXW0000) fails CI: route the mesh through psk_to_fbx.py instead.
"""
import subprocess
import sys

SHARED = {"l2-unity/Assets/Editor/L2EffectGenerator/Blender/io_import_scene_unreal_psa_psk_280.py"}
LEGACY = {
    "l2-unity/Assets/Editor/L2EffectGenerator/Import/L2EffectGeneratorPskMesh.cs",
    "tools/interlude/psk_import_patched.py",
}
# Read-only offline .psk rig metadata inspectors (explicit exception approved by Nikita,
# 2026-12-18). They read skeleton/weight chunks to write JSON metadata only and never
# import meshes into Unity, so the single mesh importer pipeline stays intact.
METADATA_INSPECTORS = {
    "tools/interlude/export_part_rig_metadata.py",
}
SOURCE_EXT = (".py", ".cs", ".sh", ".js", ".ts", ".java", ".cpp", ".c", ".h")
SELF = "scripts/check-single-psk-importer.py"


def main():
    files = subprocess.run(["git", "ls-files"], capture_output=True, text=True, check=True).stdout.split("\n")
    bad = []
    for path in files:
        if not path.endswith(SOURCE_EXT) or path == SELF or path in SHARED or path in LEGACY or path in METADATA_INSPECTORS:
            continue
        try:
            with open(path, "rb") as f:
                data = f.read()
        except (FileNotFoundError, IsADirectoryError):
            continue  # sparse checkout
        if b"PNTS0000" in data or b"VTXW0000" in data:
            bad.append(path)
    if bad:
        for p in bad:
            print(f"second PSK parser: {p} — import through psk_to_fbx.py (see {SELF})", file=sys.stderr)
        return 1
    print("ok: single PSK importer (psk_to_fbx.py + addon); legacy readers frozen:", len(LEGACY))
    return 0


if __name__ == "__main__":
    sys.exit(main())
