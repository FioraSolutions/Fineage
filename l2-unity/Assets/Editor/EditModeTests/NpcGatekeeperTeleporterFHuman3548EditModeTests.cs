using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3548 — female human gatekeepers (Trisha / teleporter FHuman) must idle with the C6
/// <c>Wait</c> take on the same rig as shipped locomotion clips (LineageNPCs4), not the legacy
/// LineageNPCs skeleton that mismatches runtime clip resolution.
/// </summary>
public sealed class NpcGatekeeperTeleporterFHuman3548EditModeTests
{
    const string NpcgrpMesh = "LineageNPCs.a_teleporter_FHuman_m00";
    const string MeshStem = "a_teleporter_fhuman_m00";
    const string MeshAnim = "a_teleporter_FHuman_anim";
    const string LineageNPCs4Prefab =
        "Assets/Resources/Data/Animations/LineageNPCs4/a_teleporter_FHuman_m00/a_teleporter_FHuman_m00.prefab";
    const int TrishaNpcId = 30059;
    const int ExpectedWaitBindingCount = 1100;

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void NpcPrefabIndex_maps_teleporter_FHuman_mesh_to_LineageNPCs4_prefab()
    {
        string indexPath = Path.Combine(Application.streamingAssetsPath, NpcPrefabIndex.RelativePath);
        Assume.That(File.Exists(indexPath), "NpcPrefabIndex.json missing");
        NpcPrefabIndex.ClearForTests();

        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(NpcgrpMesh, out string resourcesPath),
            "npcgrp mesh must be indexed");
        StringAssert.Contains("/LineageNPCs4/", resourcesPath);
        StringAssert.Contains("a_teleporter_FHuman_m00", resourcesPath);

        GameObject prefab = NpcPrefabResources.LoadGameObject(resourcesPath);
        Assert.IsNotNull(prefab, "indexed prefab must load");
        Assert.IsTrue(NpcPrefabResources.LooksLikeNpcPrefab(prefab));
    }

    [Test]
    public void LineageNPCs4_teleporter_prefab_base_wait_is_looping_Wait_take()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LineageNPCs4Prefab);
        Assert.IsNotNull(prefab, LineageNPCs4Prefab);

        var animator = prefab.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator);
        Assert.IsInstanceOf<AnimatorOverrideController>(animator.runtimeAnimatorController);

        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(animator);
        Assert.IsNotNull(wait, "baked override must expose base wait");
        StringAssert.Contains("ao_wait", wait.name.ToLowerInvariant());
        StringAssert.DoesNotContain("spwait", wait.name.ToLowerInvariant());
        StringAssert.DoesNotContain("wait_hand", wait.name.ToLowerInvariant());
        StringAssert.DoesNotContain("wait_1hs", wait.name.ToLowerInvariant());
        Assert.IsTrue(wait.isLooping, "peaceful wait must loop");
        Assert.GreaterOrEqual(AnimationUtility.GetCurveBindings(wait).Length, 20);
    }

    [Test]
    public void Runtime_bind_resolves_Wait_from_LineageNPCs4_folder_matching_npcgrp_mesh()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LineageNPCs4Prefab);
        var animator = prefab.GetComponentInChildren<Animator>(true);
        var source = animator.runtimeAnimatorController as AnimatorOverrideController;
        Assert.IsNotNull(source);

        string effectiveWeapon = NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
            MeshStem,
            MeshAnim,
            null,
            AnimTweenTable.Instance);
        Assert.IsNull(effectiveWeapon, "teleporter FHuman is unarmed in AnimTween");

        AnimatorOverrideController built = NpcAnimationClipBinder.BuildLocomotionOverride(
            source,
            MeshStem,
            null);
        Assert.IsNotNull(built);

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        built.GetOverrides(pairs);
        AnimationClip waitKey = pairs.FirstOrDefault(p =>
            p.Key != null && NpcWaitClipResolver.IsBaseWaitSlot(p.Key.name)).Key;
        Assert.IsNotNull(waitKey);

        AnimationClip boundWait = built[waitKey];
        Assert.IsNotNull(boundWait, "runtime binder must resolve wait for " + MeshAnim);
        StringAssert.Contains(
            "LineageNPCs4/",
            AssetDatabase.GetAssetPath(boundWait));
        StringAssert.Contains(".ao_wait", boundWait.name.ToLowerInvariant());
        Assert.AreEqual(ExpectedWaitBindingCount, AnimationUtility.GetCurveBindings(boundWait).Length);
    }

    [Test]
    public void TryLoadCreatureLocomotion_plain_Wait_resolves_LineageNPCs4_take_not_legacy_hand()
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            MeshStem,
            MeshStem,
            MeshAnim,
            "wait",
            null);
        Assert.IsNotNull(clip);
        string path = AssetDatabase.GetAssetPath(clip);
        StringAssert.Contains("LineageNPCs4", path);
        StringAssert.Contains(".ao_Wait", clip.name);
        Assert.AreNotEqual(
            "Assets/Resources/Data/Animations/LineageNPCs/a_teleporter_FHuman_m00/Model/a_teleporter_FHuman_m00.ao_wait_Hand.003.anim",
            path);
    }

    [Test]
    public void Gatekeeper_Trisha_npcgrp_mesh_matches_indexed_teleporter_FHuman()
    {
        var npcGrps = new NpcgrpTable();
        npcGrps.Initialize();
        Npcgrp grp = npcGrps.GetNpcgrp(TrishaNpcId);

        Assert.IsNotNull(grp, "npc 30059 Trisha must exist in npcgrp");
        Assert.AreEqual(NpcgrpMesh, grp.Mesh);
    }
}