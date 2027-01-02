using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3050 group F: H5 table rows name <c>l2_4614_skill</c> / <c>l2_4159_skill</c> classes absent from LineageSkillEffect.u;
/// catalog returns Unresolved (fail-soft) without throwing.
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupFEditModeTests
{
    static readonly (int SkillId, string ExpectedClassInMessage)[] GroupFSkills =
    {
        (4144, "l2_4614_skill"),
        (4159, "l2_4159_skill"),
    };

    [TestCaseSource(nameof(GroupFUnresolvedCases))]
    public void Mob_group_F_skill_stays_unresolved_fail_soft_without_throw(int skillId, string h5Class)
    {
        SkillVisualResolution resolution =
            SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
        Assert.AreEqual(SkillVisualStatus.Unresolved, resolution.Status, "skill " + skillId);
        Assert.AreEqual(SkillVisualCatalog.SourceTable, resolution.Source);
        StringAssert.Contains(h5Class, string.Join(";", resolution.MissingAssets));
        StringAssert.Contains(SkillVisualCatalog.H5PlacementPath, string.Join(";", resolution.MissingAssets));
        Assert.AreEqual(0, resolution.Actions.Count);
    }

    [Test]
    public void Group_F_skills_remain_on_allowlist_group_F_at_level_one()
    {
        var violations = MobSkillUnresolvedVfx3050EditModeTests.EvaluateLevelOneShrinkGuard(
            MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
        foreach ((int skillId, _) in GroupFSkills)
        {
            Assert.IsFalse(
                violations.Exists(v => v.Contains("skill=" + skillId) && v.Contains("new failure")),
                "skill " + skillId + " must not trip shrink guard:\n" + string.Join("\n", violations));
        }
    }

    static IEnumerable<TestCaseData> GroupFUnresolvedCases()
    {
        for (int i = 0; i < GroupFSkills.Length; i++)
        {
            (int skillId, string h5Class) = GroupFSkills[i];
            yield return new TestCaseData(skillId, h5Class).SetName("Skill_" + skillId);
        }
    }
}