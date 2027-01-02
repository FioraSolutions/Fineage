using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2601: Interlude NPC locomotion catalog resolution, weapon-only town NPC stance normalization,
/// and non-throwing missing-row diagnostics.
/// </summary>
public sealed class NpcSpawnAnimResourceTake2601EditModeTests
{
    const string NpcOverrideFolder = "Assets/Resources/Data/Animations/Animator/Npc";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void TryLoadCreatureLocomotion_fox_m00_locomotion_clips_load_from_npcgrp_folder()
    {
        string[] slots = { "wait", "walk", "run", "atk01", "atkwait" };
        for (int i = 0; i < slots.Length; i++)
        {
            string slot = slots[i];
            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
                "fox_m00",
                "fox_m00",
                "Fox_anim",
                slot,
                null);
            Assert.IsNotNull(clip, "fox_m00 slot " + slot);
            StringAssert.StartsWith("fox_m00.ao_", clip.name);
        }
    }

    [Test]
    public void TryLoadCreatureLocomotion_plainRun_traderFElf_resolves_without_throw()
    {
        Assert.DoesNotThrow(() =>
        {
            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
                "a_trader_felf_m00",
                "a_trader_felf_m00",
                "a_trader_FElf_anim",
                "run",
                null);
            Assert.IsNotNull(clip, "catalog maps AnimTween run to Run_Hand take");
            StringAssert.Contains("Run_Hand", clip.name);
        });
    }

    [Test]
    public void TryLoadCreatureLocomotion_walkHand_commonPeopleMElf_resolves_without_throw()
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_common_people_melf_m00",
            "a_common_people_melf_m00",
            "a_common_people_MElf_anim",
            "walk",
            null);
        Assert.IsNotNull(clip, "walk_hand Unity-dedup take must load");
        StringAssert.Contains("walk_hand", clip.name.ToLowerInvariant());
    }

    [TestCase("wait", "wait_1hs")]
    [TestCase("walk", "walk_1hs")]
    [TestCase("run", "run_1hs")]
    [TestCase("atkwait", "atkwait_hand")]
    public void TryLoadCreatureLocomotion_fighterguildTeacherMHuman_resolves_shipped_1hs_and_hand_takes(
        string slot,
        string expectedTakeFragment)
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_Mhuman_anim",
            slot,
            null);
        Assert.IsNotNull(clip, "catalog must map plain " + slot + " to shipped take for a_fighterguild_teacher_Mhuman_anim");
        StringAssert.Contains(expectedTakeFragment, clip.name.ToLowerInvariant());
    }

    [TestCase("a_fighterguild_teacher_fdarkelf_m00", "a_fighterguild_teacher_FDarkElf_anim", "wait")]
    [TestCase("a_mageguild_teacher_fdarkelf_m00", "a_mageguild_teacher_FDarkElf_anim", "wait")]
    [TestCase("e_collector_teacher_mdwarf_m00", "e_collector_teacher_MDwarf_anim", "wait")]
    public void TryLoadCreatureLocomotion_plainWait_with_1hs_only_shipped_take_resolves(
        string folderStem,
        string meshAnim,
        string slot)
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            folderStem,
            folderStem,
            meshAnim,
            slot,
            null);
        Assert.IsNotNull(clip, "catalog must map plain " + slot + " to shipped *_1HS take for " + meshAnim);
        StringAssert.Contains("wait_1hs", clip.name.ToLowerInvariant());
    }

    [TestCase("a_wharfinger_mhuman_m00", "a_wharfinger_MHuman_anim")]
    [TestCase("a_fisherA_Mhuman_m00", "a_wharfinger_MHuman_anim")]
    public void TryLoadCreatureLocomotion_fishingGuildMesh_plainWait_resolves_wait_Pole_take(
        string folderStem,
        string meshAnim)
    {
        Assert.AreEqual(
            "pole",
            NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
                folderStem,
                meshAnim,
                null,
                AnimTweenTable.Instance));

        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            folderStem,
            folderStem,
            meshAnim,
            "wait",
            "pole");
        Assert.IsNotNull(clip);
        StringAssert.Contains("wait_pole", clip.name.ToLowerInvariant());
    }

    [Test]
    public void TryLoadCreatureLocomotion_missingResourceTakeRow_logs_error_and_returns_null()
    {
        LogAssert.Expect(
            LogType.Error,
            new Regex(
                @"\[InterludeAnim\] clip missing InterludeAnimResourceTake catalog row missing.*"
                + @"sequence=atk01.*reason=missing_take_row.*meshAnim=a_fighterguild_teacher_Mhuman_anim"));

        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_Mhuman_anim",
            "atk01",
            null);
        Assert.IsNull(clip);
    }

    [TestCase("pixy_anim")]
    [TestCase("wolf_anim")]
    [TestCase("gremlin_anim")]
    [TestCase("a_teleporter_FHuman_anim")]
    public void NormalizeWeaponSuffix_handOnBareMonsterMesh_falls_back_to_unarmed(string meshAnim)
    {
        Assert.IsNull(NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, "hand", AnimTweenTable.Instance));
    }

    [TestCase("gremlin_m00", "gremlin_anim")]
    [TestCase("a_teleporter_fhuman_m00", "a_teleporter_FHuman_anim")]
    public void TryLoadCreatureLocomotion_gremlinAndTeleporter_withNormalizedHandSuffix_loads_wait_walk_run(
        string folderStem,
        string meshAnim)
    {
        string effective = NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, "hand", AnimTweenTable.Instance);
        Assert.IsNull(effective);
        foreach (string slot in new[] { "wait", "walk", "run" })
        {
            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
                folderStem,
                folderStem,
                meshAnim,
                slot,
                effective);
            Assert.IsNotNull(clip, meshAnim + " " + slot + " must load");
        }
    }

    [TestCase("a_fighterguild_master_MHuman_anim", null)]
    [TestCase("a_fighterguild_master_MHuman_anim", "")]
    [TestCase("a_fighterguild_master_MHuman_anim", "hand")]
    [TestCase("a_common_peopleA_MHuman_anim", null)]
    [TestCase("a_common_peopleA_MHuman_anim", "hand")]
    [TestCase("a_maidB_FHuman_anim", null)]
    [TestCase("a_teleporter_FElf_anim", "hand")]
    [TestCase("a_guard_MHuman_anim", null)]
    public void NormalizeWeaponSuffix_unarmedOrHandOnWeaponOnlyNpc_falls_back_to_1hs(
        string meshAnim,
        string weaponSuffix)
    {
        Assert.AreEqual(
            "1hs",
            NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, weaponSuffix, AnimTweenTable.Instance));
    }

    [TestCase("a_fighterguild_master_MHuman_anim", "bow", "bow")]
    [TestCase("a_fighterguild_master_MHuman_anim", "pole", "pole")]
    [TestCase("a_fighterguild_master_MHuman_anim", "1hs", "1hs")]
    [TestCase("a_fighterguild_master_MHuman_anim", "dual", "dual")]
    public void NormalizeWeaponSuffix_explicitWeaponOnWeaponOnlyNpc_preserves_stance(
        string meshAnim,
        string weaponSuffix,
        string expected)
    {
        Assert.AreEqual(
            expected,
            NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, weaponSuffix, AnimTweenTable.Instance));
    }

    [Test]
    public void TryLoadCreatureLocomotion_fighterguildMasterMHuman_normalizedUnarmed_loads_1hs_locomotion()
    {
        string effective = NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(
            "a_fighterguild_master_MHuman_anim",
            "hand",
            AnimTweenTable.Instance);
        Assert.AreEqual("1hs", effective);

        foreach (string slot in new[] { "wait", "walk", "run", "atkwait", "atk01" })
        {
            AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
                "a_fighterguild_master_mhuman_m00",
                "a_fighterguild_master_mhuman_m00",
                "a_fighterguild_master_MHuman_anim",
                slot,
                effective);
            Assert.IsNotNull(clip, "a_fighterguild_master_MHuman_anim " + slot + " (1hs) must load");
            StringAssert.Contains("_1hs", clip.name.ToLowerInvariant());
        }
    }

    [Test]
    public void MonsterBinder_withHandSuffix_does_not_log_missing_hand_stance()
    {
        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            NpcOverrideFolder + "/wolf_m00.overrideController");
        if (asset == null)
        {
            Assert.Ignore("wolf override controller not present");
            return;
        }

        AnimatorOverrideController oc = Object.Instantiate(asset);
        try
        {
            AnimatorOverrideController built = null;
            Assert.DoesNotThrow(() => built = NpcAnimationClipBinder.BuildLocomotionOverride(oc, "wolf_m00", "hand"));
            Assert.IsNotNull(built);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(built.overridesCount);
            built.GetOverrides(pairs);
            bool anyWait = false;
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].Key != null && pairs[i].Key.name.ToLowerInvariant().Contains("wait"))
                {
                    anyWait = true;
                    Assert.IsNotNull(built[pairs[i].Key], "wait slot should bind under unarmed fallback");
                    break;
                }
            }

            Assert.IsTrue(anyWait);
        }
        finally
        {
            Object.DestroyImmediate(oc);
        }
    }
}
