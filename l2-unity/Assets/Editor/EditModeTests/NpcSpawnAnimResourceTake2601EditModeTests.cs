using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2601: missing InterludeAnimResourceTake rows and bad weapon suffix must log loudly but never abort NPC bind/spawn.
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

    [Test]
    public void TryLoadCreatureLocomotion_missingResourceTakeRow_logs_error_and_returns_null()
    {
        LogAssert.Expect(
            LogType.Error,
            new Regex(
                @"\[InterludeAnim\] clip missing InterludeAnimResourceTake catalog row missing.*"
                + "animTweenSequence=run meshAnim=a_fighterguild_teacher_Mhuman_anim"));

        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_mhuman_m00",
            "a_fighterguild_teacher_Mhuman_anim",
            "run",
            null);
        Assert.IsNull(clip);
    }

    [Test]
    public void NpcAnimationClipBinder_teacherMHuman_missingRunClip_does_not_throw()
    {
        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            NpcOverrideFolder + "/a_fighterguild_teacher_MHuman_m00.overrideController");
        if (asset == null)
        {
            Assert.Ignore("override controller not present in this checkout");
            return;
        }

        AnimatorOverrideController oc = Object.Instantiate(asset);
        try
        {
            Assert.DoesNotThrow(() =>
                NpcAnimationClipBinder.BuildLocomotionOverride(oc, "a_fighterguild_teacher_mhuman_m00", null));
        }
        finally
        {
            Object.DestroyImmediate(oc);
        }
    }

    [TestCase("pixy_anim")]
    [TestCase("wolf_anim")]
    [TestCase("gremlin_anim")]
    [TestCase("a_teleporter_FHuman_anim")]
    public void NormalizeWeaponSuffix_handOnBareMonsterMesh_falls_back_to_unarmed(string meshAnim)
    {
        Assert.IsNull(NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, "hand", AnimTweenTable.Instance));
    }

    [TestCase("a_fighterguild_master_MHuman_anim")]
    public void NormalizeWeaponSuffix_unknownHandOnWeaponOnlyNpc_keeps_suffix(string meshAnim)
    {
        Assert.AreEqual("hand", NpcAnimationClipBinder.NormalizeWeaponSuffixForMesh(meshAnim, "hand", AnimTweenTable.Instance));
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