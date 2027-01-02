using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// Refs #3050 group E: imported LineageEffect leaf prefabs under <c>imported-missing/</c>; mob skills become Ready at level 1.
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupEEditModeTests
{
    static readonly int[] GroupEReadySkills =
    {
        4018, 4019, 4068, 4069, 4105, 4106, 4107, 4109, 4110, 4111, 4112, 4113,
        4124, 4127, 4128, 4129, 4130, 4131, 4135, 4139, 4141, 4142, 4156,
        4216, 4217, 4229, 4230, 4231, 4251, 4255, 4314, 4315, 4495, 4496,
        4689, 4690, 5045, 5110,
    };

    static readonly int[] StillAllowlistedGroupE =
    {
        4584, 4656, 4776,
    };

    [TestCaseSource(nameof(GroupEReadyCases))]
    public void Mob_group_E_skill_is_ready_after_importing_lineage_effect_leaf_prefabs(int skillId)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status, "skill " + skillId);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, resolution.Source, "skill " + skillId);
    }

    [TestCaseSource(nameof(StillMissingCases))]
    public void Mob_group_E_residual_stays_missing_effect_class_absent_from_interlude_lineageeffect_u(int skillId)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.AreEqual(SkillVisualStatus.Missing, resolution.Status, "skill " + skillId);
    }

    static IEnumerable<TestCaseData> GroupEReadyCases()
    {
        for (int i = 0; i < GroupEReadySkills.Length; i++)
        {
            int skillId = GroupEReadySkills[i];
            yield return new TestCaseData(skillId).SetName("Skill_" + skillId);
        }
    }

    static IEnumerable<TestCaseData> StillMissingCases()
    {
        for (int i = 0; i < StillAllowlistedGroupE.Length; i++)
        {
            int skillId = StillAllowlistedGroupE[i];
            yield return new TestCaseData(skillId).SetName("Skill_" + skillId);
        }
    }

    static SkillVisualResolution Resolve(int skillId) =>
        SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
}