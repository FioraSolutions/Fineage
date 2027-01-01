using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #3020 / #3026: Manor Manager (chamberlain) and fisher idle/material wiring.</summary>
public sealed class NpcIdleChamberlainFisher3020EditModeTests
{
    const string ChamberlainPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_chamberlain_MHuman_m00/a_chamberlain_MHuman_m00.prefab";
    const string FisherPrefab =
        "Assets/Resources/Data/Animations/LineageNPCs/a_fisherA_Mhuman_m00/a_fisherA_Mhuman_m00.prefab";
    const string ChamberlainModelDir =
        "Assets/Resources/Data/Animations/LineageNPCs/a_chamberlain_MHuman_m00/Model";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void L2NpcImportBatch_MergeSiblingModelAnimClips_includes_chamberlain_wait_on_disk()
    {
        var map = new Dictionary<string, AnimationClip>();
        L2NpcImportBatch.MergeSiblingModelAnimClips(
            "a_chamberlain_MHuman_m00",
            ChamberlainModelDir,
            map);
        Assert.IsTrue(
            map.Keys.Any(k => k.Contains("wait_1hs")),
            "chamberlain shipped wait_1HS take must be indexed from Model/*.anim");
    }

    [Test]
    public void Chamberlain_prefab_has_animator_with_peaceful_base_wait_override()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChamberlainPrefab);
        Assert.IsNotNull(prefab, ChamberlainPrefab);

        var animator = prefab.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator, "Manor Manager prefab must have Animator");
        Assert.IsInstanceOf<AnimatorOverrideController>(animator.runtimeAnimatorController);

        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(animator);
        Assert.IsNotNull(wait, "chamberlain must resolve base wait after import");
        StringAssert.Contains("wait", wait.name.ToLowerInvariant());
        StringAssert.DoesNotContain("spwait", wait.name.ToLowerInvariant());
        Assert.IsTrue(wait.isLooping, "peaceful wait must loop");
    }

    [Test]
    public void Fisher_prefab_has_four_distinct_material_slots_and_peaceful_wait()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FisherPrefab);
        Assert.IsNotNull(prefab, FisherPrefab);

        var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.IsNotNull(smr);
        Assert.AreEqual(4, smr.sharedMaterials.Length, "fisher must expose b00/b01/f/h slots per npcgrp");
        int distinct = smr.sharedMaterials.Where(m => m != null).Select(m => m.name).Distinct().Count();
        Assert.AreEqual(4, distinct, "fisher must not share one material across face/body/hair");

        var animator = prefab.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator);
        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(animator);
        Assert.IsNotNull(wait, "fisher base wait");
        StringAssert.Contains("wait", wait.name.ToLowerInvariant());
    }

    [Test]
    public void TryLoadCreatureLocomotion_fisherA_Mhuman_wait_resolves_from_shipped_folder()
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_fisherA_Mhuman_m00",
            "a_fisherA_Mhuman_m00",
            "a_wharfinger_MHuman_anim",
            "wait",
            "pole");
        Assert.IsNotNull(clip);
        StringAssert.Contains("fisherA_Mhuman_m00", clip.name);
        StringAssert.Contains("wait_pole", clip.name.ToLowerInvariant());
    }

    [Test]
    public void Fisher_prefab_base_wait_override_is_wait_Pole_not_hand_or_1hs()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FisherPrefab);
        Assert.IsNotNull(prefab);

        var animator = prefab.GetComponentInChildren<Animator>(true);
        AnimationClip wait = NpcWaitClipResolver.ResolveBaseWait(animator);
        Assert.IsNotNull(wait);
        StringAssert.Contains("wait_pole", wait.name.ToLowerInvariant());
    }

    [Test]
    public void TryLoadCreatureLocomotion_chamberlain_wait_resolves_wait_1hs_take()
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_chamberlain_MHuman_m00",
            "a_chamberlain_MHuman_m00",
            "a_chamberlain_MHuman_anim",
            "wait",
            null);
        Assert.IsNotNull(clip);
        StringAssert.Contains("wait_1hs", clip.name.ToLowerInvariant());
    }
}