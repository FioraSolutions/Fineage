#!/usr/bin/env python3
"""Render-state writers: one apply point for UE2 props, a frozen list of everything else.

Duplicate-paths §2 (#2042). `L2Ue2MaterialApply` is the only code allowed to derive cull / blend /
ZWrite / alpha-clip state from original UE2 props. Every other C# file that writes one of those
material properties (SetFloat/SetInt/PropertyToID of _Cull, _ZWrite, _SrcBlend, _DstBlend,
_Surface, _AlphaClip, _Cutoff, _AlphaThreshold, _AlphaClipThreshold, _BlendOp, _ZTest) must be
listed below with a reason and a maximum number of writes:

  OWN_STATE   the file owns a material of its own (sky, water, UI arrow, fade, glow ...), so its
              state is presentation state, not UE2 props. May stay.
  TO_ROUTE    the file still derives UE2 state itself; it is a known second path. The count is a
              ratchet: it may only go down, and the day it reaches 0 the entry must be deleted.

A new writer, or a higher count, fails CI. A lower count also fails ("lower the allowlist") so the
ratchet only ever tightens. Limits: a write through a string held in a variable is not seen.
"""
from __future__ import annotations

import re
import subprocess
import sys

APPLY = "l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2Ue2MaterialApply.cs"
PROPS = ("_Cull|_ZWrite|_SrcBlend|_DstBlend|_Surface|_AlphaClip|_Cutoff|_AlphaThreshold|"
         "_AlphaClipThreshold|_BlendOp|_ZTest")
WRITE = re.compile(r'(?:SetFloat|SetInt|PropertyToID)\(\s*"(?:' + PROPS + r')"')
GREP_ERE = r'(SetFloat|SetInt|PropertyToID)\([[:space:]]*"(' + PROPS + r')"'  # same pattern for git grep -E
A = "l2-unity/Assets/"

OWN_STATE = {
    "Scripts/Fineage.Game/Rendering/L2SkyBackdropMaterial.cs": (8, "sky backdrop material"),
    "Scripts/Fineage.Game/Rendering/L2WaterMaterial.cs": (2, "water shader material (L2/World/Water*)"),
    "Scripts/Rendering/Sky/L2CloudSimple.cs": (2, "cloud layer material"),
    "Scripts/Fineage.Game/Rendering/EntityStunStars.cs": (3, "stun-star FX billboard"),
    "Scripts/UI/Game/Quest/QuestOverheadDirectionArrow.cs": (5, "quest arrow (UI overlay)"),
    "Scripts/Game/Manager/MonsterManager/Dead/L2ActorFade.cs": (3, "death fade of a live actor"),
    "Scripts/Game/Manager/MonsterManager/Dead/L2ActorFade.Apply.Helpers.cs": (1, "death fade of a live actor"),
    "Scripts/Game/Manager/MonsterManager/DeadMonster.Core.cs": (1, "death fade of a live actor"),
    "Scripts/Game/Item/DropVisual/ItemDropMaterialService.Apply.Helpers.cs": (2, "drop-item tint material"),
    "Scripts/Fineage.Game/Combat/ItemEnchantGlowView.cs": (2, "enchant glow overlay"),
    "Scripts/Fineage.Game/Combat/WeaponAttachMirrorMaterials.cs": (1, "mirrored weapon material clone"),
    "Scripts/Rendering/L2FxCompositor/L2NameplateOverlayQueue.Core.cs": (1, "nameplate overlay queue"),
    "Scripts/Rendering/L2FxCompositor/L2NameplateOverlayQueue.Helpers.cs": (1, "nameplate overlay queue"),
    "Scripts/UI/Game/Nameplate/Rendering/L2NameplateScreenBatch.Core.cs": (1, "nameplate batch"),
    "Scripts/UI/Game/Nameplate/Rendering/L2NameplateScreenBatch.Upload.Core.cs": (1, "nameplate batch"),
    "Scripts/Fineage.Game/Rendering/Terrain/L2TerrainLayerStack.cs": (1, "terrain layer stack material"),
}
TO_ROUTE = {
    "Editor/Terrain/L2InterludeMaterialBinder.cs": (17, "bake binder writes cull/clip/blend/ZWrite from props itself "
                                                       "(incl. a 0.5 AlphaRef default); route through L2Ue2MaterialApply"),
    "Scripts/Tools/Terrain/Builder/L2MaterialBuilder.Save.Helpers.cs": (6, "terrain/brush builder writes _Cull/_Surface/_DstBlend"),
    "Scripts/Tools/Terrain/Builder/L2MaterialBuilder.Save.Core.cs": (2, "terrain/brush builder writes _AlphaClip"),
    "Editor/L2ActorMaterialSetup.Editor.cs": (8, "actor skins: blend/ZWrite kept local; cull+clip already shared"),
    "Editor/L2ActorRaceMaterials.cs": (1, "actor race materials"),
    "Editor/L2OrcNpcPrefabBuilder.cs": (2, "orc prefab builder"),
    "Editor/L2OrcRacePrefabBuilder.cs": (2, "orc prefab builder"),
    "Editor/L2WeaponPrefabBuilder.cs": (5, "weapon prefab builder"),
    "Editor/L2World/L2FloorModulate2XMenus.cs": (1, "floor modulate menu"),
    "Editor/L2World/L2StaticMeshModulate2XMenus.cs": (3, "static-mesh modulate menu"),
}
ALLOW = {A + k: v + ("OWN_STATE",) for k, v in OWN_STATE.items()}
ALLOW.update({A + k: v + ("TO_ROUTE",) for k, v in TO_ROUTE.items()})


def check(counts: dict[str, int]) -> list[str]:
    errors = []
    for path, n in sorted(counts.items()):
        if path == APPLY or "/Tests/" in path:
            continue
        entry = ALLOW.get(path)
        if entry is None:
            errors.append(f"{path}: {n} direct render-state write(s) (cull/blend/ZWrite/clip). UE2 state goes through "
                          "L2Ue2MaterialApply (+ L2TwoSidedMaterials); if this file owns its material, add it to "
                          "OWN_STATE in scripts/check-render-state-writers.py with a reason")
        elif n > entry[0]:
            errors.append(f"{path}: {n} render-state writes, allowlist {entry[0]} ({entry[2]}). Do not add writers; "
                          "route the new state through L2Ue2MaterialApply")
        elif n < entry[0]:
            errors.append(f"{path}: {n} render-state writes, allowlist still says {entry[0]}; lower it "
                          "(or delete the entry at 0) in scripts/check-render-state-writers.py")
    for path in sorted(ALLOW):
        if path not in counts and path != APPLY:
            errors.append(f"{path}: allowlisted but has no render-state writes any more (or was moved); delete the entry")
    return errors


def scan() -> dict[str, int]:
    res = subprocess.run(["git", "grep", "--cached", "-c", "-E", GREP_ERE, "--", "l2-unity/Assets/*.cs"],
                         text=True, capture_output=True)
    if res.returncode not in (0, 1):
        raise SystemExit("git grep failed: " + res.stderr.strip())
    out = {}
    for line in res.stdout.splitlines():
        path, n = line.rsplit(":", 1)
        out[path] = int(n)
    return out


def self_test() -> None:
    assert WRITE.search('m.SetFloat("_Cull", 0f);')
    assert WRITE.search('static readonly int Z = Shader.PropertyToID("_ZWrite");')
    assert not WRITE.search('m.SetFloat("_SwaySpeed", 1f);')
    assert not WRITE.search('m.SetFloat("_CullMode2", 1f);')
    f = A + "Scripts/New/Thing.cs"
    assert check({f: 1}), "new writer must fail"
    k = next(iter(ALLOW))
    assert not check({p: v[0] for p, v in ALLOW.items()}), "exact counts pass"
    assert check({**{p: v[0] for p, v in ALLOW.items()}, k: ALLOW[k][0] + 1}), "higher count must fail"
    assert check({**{p: v[0] for p, v in ALLOW.items()}, k: ALLOW[k][0] - 1}), "lower count must fail (ratchet)"
    assert check({p: v[0] for p, v in ALLOW.items() if p != k}), "stale allowlist entry must fail"
    assert not check({**{p: v[0] for p, v in ALLOW.items()}, APPLY: 5}), "the apply point may write"
    print("check-render-state-writers: self-test ok")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0
    errors = check(scan())
    for e in errors:
        print("ERROR " + e, file=sys.stderr)
    if errors:
        print(f"check-render-state-writers: {len(errors)} problems", file=sys.stderr)
        return 1
    print("check-render-state-writers: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
