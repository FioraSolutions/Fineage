using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3095: NpcAnimationClipBinder must load locomotion from the npcgrp meshStem folder, not the first
/// unrelated override clip on the AnimatorOverrideController (e.g. SpWait01 reused across slots).
/// </summary>
public sealed class NpcAnimationClipBinderClipFileStemEditModeTests
{
    const string TraderFOrcOc =
        "Assets/Resources/Data/Animations/Animator/Npc/e_trader_FOrc_m00.overrideController";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void TraderFOrc_null_wait_override_loads_wait_hand_from_meshStem_not_first_override_clip()
    {
        const string meshStem = "e_trader_forc_m00";
        var source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(TraderFOrcOc);
        Assert.IsNotNull(source, TraderFOrcOc);

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(source.overridesCount);
        source.GetOverrides(pairs);
        AnimationClip waitKey = pairs.FirstOrDefault(p =>
            p.Key != null && NpcWaitClipResolver.IsBaseWaitSlot(p.Key.name)).Key;
        Assert.IsNotNull(waitKey, "base wait slot on " + TraderFOrcOc);

        string firstOverrideClipName = pairs.Select(p => p.Value).FirstOrDefault(c => c != null)?.name;
        Assert.IsNotNull(firstOverrideClipName, "precondition: OC has a first non-null override clip");
        StringAssert.Contains("spwait", firstOverrideClipName.ToLowerInvariant(),
            "precondition: bake order puts SpWait (or similar) before wait — this was poisoning clipFileStem");

        AnimatorOverrideController runtimeOc = Object.Instantiate(source);
        try
        {
            runtimeOc[waitKey] = null;
            AnimatorOverrideController built =
                NpcAnimationClipBinder.BuildLocomotionOverride(runtimeOc, meshStem, null);
            Assert.IsNotNull(built);
            AnimationClip boundWait = built[waitKey];
            Assert.IsNotNull(
                boundWait,
                "wait must resolve via meshStem=" + meshStem + ", not clip stem from " + firstOverrideClipName);
            StringAssert.Contains("e_trader_forc", boundWait.name.ToLowerInvariant());
            StringAssert.Contains("wait_hand", boundWait.name.ToLowerInvariant());
            StringAssert.DoesNotContain("spwait", boundWait.name.ToLowerInvariant());
        }
        finally
        {
            Object.DestroyImmediate(runtimeOc);
        }
    }
}