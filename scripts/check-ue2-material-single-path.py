#!/usr/bin/env python3
"""One place for UE2 props, one leaf shader, one writer of foliage/actor render state.

1. Props layout. Every committed *.props.txt sits where the one writer
   (tools/interlude-extract/import_ue2_props.py, `canonical_rel`) puts it:
     Data/Textures/<pkg>/<Class>[/<Group>]/<Name>.props.txt   (Class as umodel: Shader, TexPanner, ...;
                                                               never Materials/, never Texture/)
     Data/SysTextures/<pkg>/Materials/<Name>.props.txt
     Data/StaticMeshes/<pkg>/StaticMesh/<Name>.props.txt
     Data/Animations/LineageEffect/<pkg>/StaticMesh/...       (effect meshes live with the effects)
   Anything else under Assets/ fails, naming the file and the expected folder.
2. One leaf shader. L2/World/TreeLeafModulate2X is the only leaf shader; the deleted
   L2LeafLit / L2LeafUnlit Shader Graphs (and their guids) must not come back.
3. One .mat folder. Data/Textures/<pkg>/Materials/ is the only place for a Unity material
   (TextureUtils.GetMaterialPath writes there). A .mat under Data/Textures/<pkg>/Shader/ (or any
   other umodel class folder) fails; Shader/ holds only the umodel *.props.txt. 120 twins were
   deleted earlier, the 406 Shader/-only .mat (water, interiors, ...) were moved with their
   .meta (guids kept). Editor code must not probe "/Shader/<name>.mat" either.
   (46 .mat in group sub-folders <pkg>/<Group>/Materials/ are out of this rule; listed in
   Docs/architecture/duplicate-paths.md as a follow-up.)
4. One writer. Foliage and actor apply code does not SetFloat cull / clip / blend / ZWrite
   itself; that goes through L2Ue2MaterialApply (+ L2TwoSidedMaterials for cull).
"""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import PurePosixPath

RES = "l2-unity/Assets/Resources/Data/"
DELETED_LEAF_SHADERS = {
    "7779a627e0d17b3449648b5789c43f6a": "L2LeafLit.shadergraph",
    "6e03b8e95ab43f14bb776ab49b87e133": "L2LeafUnlit.shadergraph",
}
DELETED_LEAF_NAMES = re.compile(r"L2LeafLit|L2LeafUnlit")
STATE_WRITE = re.compile(r'Set(?:Float|Int)\(\s*"(_Cull|_Cutoff|_AlphaThreshold|_AlphaClipThreshold|_SrcBlend|_DstBlend|_ZWrite)"')
# Files that apply UE2 foliage / actor material state. They must call the shared apply path.
WRITER_SCOPE = re.compile(
    r"^l2-unity/Assets/(Editor/L2World/L2(Tree|Foliage)[^/]*\.cs"
    r"|Scripts/.*/(LoginForest[^/]*|L2Ue2MaterialRuntime[^/]*)\.cs"
    r"|Editor/L2ActorMaterialSetup\.Editor\.cs)$")
# Actor skins keep their own blend/ZWrite writes for now (Resolve picks opaque vs cutout);
# cull and clip go through the shared helpers.
ACTOR_FILE = "l2-unity/Assets/Editor/L2ActorMaterialSetup.Editor.cs"
ACTOR_FORBIDDEN = {"_Cull", "_Cutoff", "_AlphaThreshold", "_AlphaClipThreshold"}
SELF_SKIP = {"scripts/check-ue2-material-single-path.py"}


def props_layout_error(path: str) -> str | None:
    if not path.endswith(".props.txt"):
        return None
    if not path.startswith(RES):
        return f"{path}: props outside Resources/Data (expected Data/Textures|SysTextures|StaticMeshes/<pkg>/...)"
    parts = PurePosixPath(path[len(RES):]).parts
    root = parts[0]
    if root == "Textures":
        if len(parts) < 4:
            return f"{path}: expected Data/Textures/<pkg>/<Class>[/<Group>]/<Name>.props.txt"
        if parts[2] in ("Materials", "Texture"):
            return (f"{path}: Textures props live in the umodel class folder (Shader/, TexPanner/, ...), "
                    f"not {parts[2]}/; place it with tools/interlude-extract/import_ue2_props.py")
        return None
    if root == "SysTextures":
        if len(parts) != 4 or parts[2] != "Materials":
            return (f"{path}: SysTextures props live flat in Data/SysTextures/<pkg>/Materials/<Name>.props.txt "
                    "(import_ue2_props.py --roots SysTextures)")
        return None
    if root == "Animations":
        # Effect StaticMesh skin lists sit next to the effect meshes (L2EffectGenerator).
        if len(parts) >= 5 and parts[1] == "LineageEffect" and parts[3] == "StaticMesh":
            return None
        return f"{path}: effect props live in Data/Animations/LineageEffect/<pkg>/StaticMesh/"
    if root == "StaticMeshes":
        if len(parts) != 4 or parts[2] != "StaticMesh":
            return f"{path}: StaticMeshes props live in Data/StaticMeshes/<pkg>/StaticMesh/<Name>.props.txt"
        return None
    return f"{path}: props outside Textures/SysTextures/StaticMeshes"


def state_write_errors(path: str, text: str) -> list[str]:
    if not WRITER_SCOPE.match(path):
        return []
    out = []
    for n, line in enumerate(text.splitlines(), 1):
        for m in STATE_WRITE.finditer(line):
            prop = m.group(1)
            if path == ACTOR_FILE and prop not in ACTOR_FORBIDDEN:
                continue
            out.append(f"{path}:{n}: writes {prop} directly; use L2Ue2MaterialApply.Apply / "
                       "ApplyAlphaClipThreshold or L2TwoSidedMaterials.Apply")
    return out


MAT_IN_CLASS_FOLDER = re.compile(r"^" + re.escape(RES) + r"Textures/([^/]+)/(?!Materials/)([^/]+)/([^/]+\.mat)$")
MAT_PATH_PROBE = re.compile(r"/Shader/[^\"\n]*\.mat\b|/Shader/\"\s*\+[^;\n]*\.mat\"")


def mat_location_errors(paths: list[str]) -> list[str]:
    errors = []
    for path in paths:
        m = MAT_IN_CLASS_FOLDER.match(path)
        if m:
            pkg, folder, name = m.groups()
            errors.append(f"{path}: .mat in the {folder}/ class folder; the one .mat location is "
                          f"Data/Textures/{pkg}/Materials/{name} ({folder}/ holds only *.props.txt). "
                          "Move it with its .meta (git mv keeps the guid)")
    return sorted(errors)


def mat_probe_errors(path: str, text: str) -> list[str]:
    if not path.endswith(".cs"):
        return []
    out = []
    for n, line in enumerate(text.splitlines(), 1):
        if MAT_PATH_PROBE.search(line):
            out.append(f"{path}:{n}: refers to a .mat under Shader/; materials live in Textures/<pkg>/Materials/ "
                       "(TextureUtils.GetMaterialPath)")
    return out


def git(*args: str) -> str:
    return subprocess.check_output(["git", *args], text=True)


def run() -> list[str]:
    errors: list[str] = []
    for path in git("ls-files", "--", "*.props.txt").splitlines():
        e = props_layout_error(path)
        if e:
            errors.append(e)
    errors.extend(mat_location_errors(git("ls-files", "--", RES + "Textures").splitlines()))
    for path in git("ls-files", "--", "l2-unity/Assets/*.cs").splitlines():
        try:
            text = open(path, encoding="utf-8", errors="replace").read()
        except FileNotFoundError:
            continue
        errors.extend(state_write_errors(path, text))
        errors.extend(mat_probe_errors(path, text))
        if DELETED_LEAF_NAMES.search(text):
            errors.append(f"{path}: references a deleted leaf Shader Graph; the leaf shader is L2/World/TreeLeafModulate2X")
    for path in git("ls-files", "--", "l2-unity/Assets/Resources/Data/Shaders/*").splitlines():
        if DELETED_LEAF_NAMES.search(path):
            errors.append(f"{path}: L2LeafLit/L2LeafUnlit were removed; one leaf shader (L2/World/TreeLeafModulate2X)")
    pattern = []
    for guid in DELETED_LEAF_SHADERS:
        pattern += ["-e", guid]
    res = subprocess.run(["git", "grep", "-l", *pattern, "--", "*.mat", "*.prefab", "*.asset", "*.unity"],
                         text=True, capture_output=True)
    if res.returncode not in (0, 1):
        errors.append("git grep failed: " + res.stderr.strip())
    for path in res.stdout.splitlines():
        if path not in SELF_SKIP:
            errors.append(f"{path}: uses a deleted leaf Shader Graph guid; bind L2/World/TreeLeafModulate2X "
                          "(leaf), L2/World/TreeModulate2X (bark) or Shader Graphs/L2Grass (grass)")
    return errors


def self_test() -> None:
    ok = [
        RES + "Textures/oren_tree_t/Shader/oren_treeleaf1_1.props.txt",
        RES + "Textures/FX_E_T/TexPanner/G/pan.props.txt",
        RES + "SysTextures/LineageNpcsTexEV/Materials/npc.props.txt",
        RES + "StaticMeshes/V_Obj_S/StaticMesh/m.props.txt",
        RES + "Animations/LineageEffect/LineageEffectsStaticmeshes/StaticMesh/Wind/w.props.txt",
    ]
    bad = [
        RES + "Textures/oren_tree_t/Materials/oren_treeleaf1_1.props.txt",
        RES + "Textures/oren_tree_t/Texture/x.props.txt",
        RES + "SysTextures/LineageNpcsTexEV/Shader/npc.props.txt",
        RES + "SysTextures/LineageNpcsTexEV/Materials/G/npc.props.txt",
        RES + "StaticMeshes/V_Obj_S/m.props.txt",
        "l2-unity/Assets/Other/x.props.txt",
    ]
    for p in ok:
        assert props_layout_error(p) is None, p
    for p in bad:
        assert props_layout_error(p), p
    tree = "l2-unity/Assets/Editor/L2World/L2TreeModulate2XMenus.cs"
    assert state_write_errors(tree, 'mat.SetFloat("_Cull", 2f);')
    assert not state_write_errors(tree, 'mat.SetFloat("_SwaySpeed", 1f);')
    assert not state_write_errors("l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2WaterMaterial.cs", 'm.SetFloat("_Cull", 0f);')
    assert state_write_errors(ACTOR_FILE, 'mat.SetFloat("_Cutoff", c);')
    assert not state_write_errors(ACTOR_FILE, 'mat.SetFloat("_ZWrite", 1f);')
    assert mat_location_errors([RES + "Textures/oren_tree_t/Shader/leaf.mat"]), "Shader/ .mat must fail"
    assert mat_location_errors([RES + "Textures/FX_E_T/TexPanner/pan.mat"]), "any class-folder .mat must fail"
    assert not mat_location_errors([
        RES + "Textures/oren_tree_t/Materials/leaf.mat",
        RES + "Textures/oren_tree_t/Shader/leaf.props.txt",
        RES + "Textures/oren_tree_t/Shader/leaf.props.txt.meta",
        RES + "Textures/oren_tree_t/Materials.meta",
    ]), "Materials/ .mat and props in Shader/ are fine"
    probe = "l2-unity/Assets/Editor/X.cs"
    assert mat_probe_errors(probe, 'string p = "Assets/Resources/Data/Textures/" + pkg + "/Shader/" + file + ".mat";')
    assert mat_probe_errors(probe, 'Load("Assets/Resources/Data/Textures/FX_E_T/Shader/WaterShader01.mat");')
    assert not mat_probe_errors(probe, 'string p = root + "/" + pkg + "/Materials/" + file + ".mat";')
    assert not mat_probe_errors(probe, 'string p = root + "/Shader/" + file + ".props.txt";')
    print("check-ue2-material-single-path: self-test ok")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0
    errors = run()
    for e in errors[:200]:
        print("ERROR " + e, file=sys.stderr)
    if errors:
        print(f"check-ue2-material-single-path: {len(errors)} problems", file=sys.stderr)
        return 1
    print("check-ue2-material-single-path: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
