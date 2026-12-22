using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2497: Out-of-combat guard NPCs (e.g. Centurion Nakusin, e_guard_MOrc_m00 with bow) must resolve peaceful
/// wait clips rather than crouched atkwait combat stance, and shipped NPC override controllers must not bake
/// atkwait into the wait slot.
/// </summary>
public sealed class NpcGuardIdleStance2497EditModeTests
{
    const string NpcOverrideFolder = "Assets/Resources/Data/Animations/Animator/Npc";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [TestCase("bow", "wait_bow", "atkwait_bow", "atk01_bow")]
    [TestCase("1hs", "wait_1hs", "atkwait_1hs", "atk01_1hs")]
    [TestCase("pole", "wait_pole", "atkwait_pole", "atk01_pole")]
    [TestCase(null, "wait_hand", "atkwait_hand", "atk01_hand")]
    public void GuardMOrc_BindsPeacefulWait_EvenIfWaitSlotWasPrePoisonedWithAtkWait(
        string weaponSuffix,
        string expectedWait,
        string expectedAtkWait,
        string expectedAtk01)
    {
        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            NpcOverrideFolder + "/e_guard_MOrc_m00.overrideController");
        Assert.IsNotNull(asset, "missing e_guard_MOrc_m00.overrideController");

        AnimatorOverrideController oc = UnityEngine.Object.Instantiate(asset);
        try
        {
            // Reproduce the pre-fix state: poison wait and atk01 slots with AtkWait_1HS.
            AnimationClip atkWait1Hs = Resources.Load<AnimationClip>(
                "Data/Animations/LineageNPCs/e_guard_MOrc_m00/Model/e_guard_MOrc_m00.ao_e_guard_MOrc_m00.ao_ao_AtkWait_1HS");
            Assert.IsNotNull(atkWait1Hs, "missing AtkWait_1HS test fixture clip");

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
            oc.GetOverrides(pairs);
            AnimationClip waitSlotKey = null;
            AnimationClip atkWaitSlotKey = null;
            AnimationClip atk01SlotKey = null;
            for (int i = 0; i < pairs.Count; i++)
            {
                string n = pairs[i].Key.name.ToLowerInvariant();
                if (NpcWaitClipResolver.IsBaseWaitSlot(pairs[i].Key.name))
                    waitSlotKey = pairs[i].Key;
                else if (n.Contains("atkwait"))
                    atkWaitSlotKey = pairs[i].Key;
                else if (n.Contains("atk01"))
                    atk01SlotKey = pairs[i].Key;
            }

            Assert.IsNotNull(waitSlotKey, "Npc_Basic must expose a wait slot");
            Assert.IsNotNull(atkWaitSlotKey, "Npc_Basic must expose an atkwait slot");
            Assert.IsNotNull(atk01SlotKey, "Npc_Basic must expose an atk01 slot");

            oc[waitSlotKey] = atkWait1Hs;
            oc[atk01SlotKey] = atkWait1Hs;

            AnimatorOverrideController built =
                NpcAnimationClipBinder.BuildLocomotionOverride(oc, "e_guard_morc_m00", weaponSuffix);
            Assert.IsNotNull(built);

            AnimationClip boundWait = built[waitSlotKey];
            AnimationClip boundAtkWait = built[atkWaitSlotKey];
            AnimationClip boundAtk01 = built[atk01SlotKey];

            Assert.IsNotNull(boundWait);
            StringAssert.Contains(expectedWait, boundWait.name.ToLowerInvariant(),
                "wait slot must resolve peaceful wait, not combat stance");
            StringAssert.DoesNotContain("atkwait", boundWait.name.ToLowerInvariant(),
                "wait slot must never hold atkwait");

            Assert.IsNotNull(boundAtkWait);
            StringAssert.Contains(expectedAtkWait, boundAtkWait.name.ToLowerInvariant());

            Assert.IsNotNull(boundAtk01);
            StringAssert.Contains(expectedAtk01, boundAtk01.name.ToLowerInvariant());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(oc);
        }
    }

    [Test]
    public void GuardMOrc_Bow_ResolveBaseWait_ReturnsPeacefulWaitBow()
    {
        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            NpcOverrideFolder + "/e_guard_MOrc_m00.overrideController");
        Assert.IsNotNull(asset);

        var go = new GameObject("TestGuardMOrc");
        AnimatorOverrideController oc = UnityEngine.Object.Instantiate(asset);
        try
        {
            Animator animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = oc;

            AnimatorOverrideController built =
                NpcAnimationClipBinder.BuildLocomotionOverride(oc, "e_guard_morc_m00", "bow");
            animator.runtimeAnimatorController = built;

            AnimationClip waitClip = NpcWaitClipResolver.ResolveBaseWait(animator);
            Assert.IsNotNull(waitClip);
            StringAssert.Contains("wait_bow", waitClip.name.ToLowerInvariant());
            StringAssert.DoesNotContain("atkwait", waitClip.name.ToLowerInvariant());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(oc);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void UnarmedOrcNpc_HandOnlyStance_BindsWaitWithoutFalseMissingErrors()
    {
        Assert.IsTrue(
            AnimTweenTable.Instance.HasLocomotionForWeapon("e_trader_MOrc_anim", null),
            "unarmed _Hand NPCs must be recognized as having an unarmed stance");

        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            NpcOverrideFolder + "/e_trader_MOrc_m00.overrideController");
        Assert.IsNotNull(asset, "missing e_trader_MOrc_m00.overrideController");

        AnimatorOverrideController oc = UnityEngine.Object.Instantiate(asset);
        try
        {
            AnimatorOverrideController built =
                NpcAnimationClipBinder.BuildLocomotionOverride(oc, "e_trader_morc_m00", null);
            LogAssert.NoUnexpectedReceived();

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(built.overridesCount);
            built.GetOverrides(pairs);
            AnimationClip boundWait = null;
            for (int i = 0; i < pairs.Count; i++)
            {
                if (NpcWaitClipResolver.IsBaseWaitSlot(pairs[i].Key.name))
                {
                    boundWait = pairs[i].Value;
                    break;
                }
            }

            Assert.IsNotNull(boundWait);
            StringAssert.Contains("wait_hand", boundWait.name.ToLowerInvariant());
            StringAssert.DoesNotContain("atkwait", boundWait.name.ToLowerInvariant());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(oc);
        }
    }

    [Test]
    public void AllShippedNpcOverrideControllers_WaitSlotIsNeverAtkWait()
    {
        string dir = Path.Combine(Application.dataPath, "Resources/Data/Animations/Animator/Npc");
        Assert.IsTrue(Directory.Exists(dir), "missing " + dir);

        string[] files = Directory.GetFiles(dir, "*.overrideController");
        Assert.Greater(files.Length, 0);

        var violations = new List<string>();
        for (int f = 0; f < files.Length; f++)
        {
            string assetPath = NpcOverrideFolder + "/" + Path.GetFileName(files[f]);
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(assetPath);
            if (oc == null)
                continue;

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
            oc.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                AnimationClip orig = pairs[i].Key;
                if (orig == null || !NpcWaitClipResolver.IsBaseWaitSlot(orig.name))
                    continue;

                AnimationClip ov = pairs[i].Value ?? orig;
                string lower = ov.name.ToLowerInvariant();
                if (lower.Contains("atkwait"))
                    violations.Add(Path.GetFileName(files[f]) + ": wait slot bound to " + ov.name);
            }
        }

        if (violations.Count > 0)
            Assert.Fail("Shipped NPC override controllers with atkwait in wait slot:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }
}
