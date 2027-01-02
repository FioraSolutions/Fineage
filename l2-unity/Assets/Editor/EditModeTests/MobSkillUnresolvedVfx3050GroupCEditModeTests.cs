using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3050 group C: H5 <c>union_target</c> phase maps like shot OnTarget impact (no projectile).
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupCEditModeTests
{
    static readonly (int SkillId, string EffectClass)[] GroupCSkills =
    {
        (5124, "su_acumen_ta"),
        (5125, "wh_mental_shield_ta"),
        (5126, "wh_bless_the_body_ta"),
        (5127, "su_acumen_ta"),
        (5128, "su_guidance_ta"),
        (5129, "sp_agility_ta"),
        (5134, "it_scroll_of_escape_ta"),
    };

    const int SharedVisualSkillId = 5124;
    const int SharedVisualAliasSkillId = 5127;
    const int OffsetZSkillId = 5134;

    [TestCaseSource(nameof(GroupCReadyCases))]
    public void Mob_group_C_skill_is_ready_at_level_one_with_union_target_impact(int skillId, string effectClass)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status, "skill " + skillId);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, resolution.Source, "skill " + skillId);
        SkillVisualAction unionTarget = FindUnionTarget(resolution, effectClass);
        Assert.NotNull(unionTarget, "skill " + skillId + " union_target action");
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, unionTarget.Timing);
        Assert.AreEqual(SkillVisualPartKind.Impact, unionTarget.Kind);
        Assert.AreEqual(9, unionTarget.AttachOn);
        Assert.IsTrue(unionTarget.OnTarget);
        Assert.IsTrue(unionTarget.OnMultiTarget);
        Assert.IsTrue(unionTarget.AssetPresent, "skill " + skillId + " prefab " + effectClass);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, unionTarget.Attachment);
    }

    [Test]
    public void Skill_5127_shares_l2_5124_skill_visual_with_skill_5124()
    {
        SkillVisualResolution a = Resolve(SharedVisualSkillId);
        SkillVisualResolution b = Resolve(SharedVisualAliasSkillId);
        Assert.AreEqual(SkillVisualStatus.Ready, a.Status);
        Assert.AreEqual(SkillVisualStatus.Ready, b.Status);
        Assert.AreEqual(a.VisualKey, b.VisualKey);
        Assert.AreEqual("l2_5124_skill", a.VisualKey);
        Assert.AreEqual(a.Actions.Count, b.Actions.Count);
        for (int i = 0; i < a.Actions.Count; i++)
        {
            Assert.AreEqual(a.Actions[i].Phase, b.Actions[i].Phase);
            Assert.AreEqual(a.Actions[i].EffectClass, b.Actions[i].EffectClass);
            Assert.AreEqual(a.Actions[i].AssetKey, b.Actions[i].AssetKey);
        }
    }

    [Test]
    public void Skill_5134_union_target_carries_offset_z_minus_one()
    {
        SkillVisualResolution resolution = Resolve(OffsetZSkillId);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status);
        SkillVisualAction unionTarget = FindUnionTarget(resolution, "it_scroll_of_escape_ta");
        Assert.NotNull(unionTarget);
        Assert.AreEqual(-1f, unionTarget.OffsetZ, 0.0001f);
    }

    static IEnumerable<TestCaseData> GroupCReadyCases()
    {
        for (int i = 0; i < GroupCSkills.Length; i++)
        {
            (int skillId, string effectClass) = GroupCSkills[i];
            yield return new TestCaseData(skillId, effectClass).SetName("Skill_" + skillId);
        }
    }

    static SkillVisualResolution Resolve(int skillId) =>
        SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);

    static SkillVisualAction FindUnionTarget(SkillVisualResolution resolution, string effectClass)
    {
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (string.Equals(action.Phase, "union_target", System.StringComparison.Ordinal) &&
                string.Equals(action.EffectClass, effectClass, System.StringComparison.Ordinal))
                return action;
        }

        return null;
    }
}