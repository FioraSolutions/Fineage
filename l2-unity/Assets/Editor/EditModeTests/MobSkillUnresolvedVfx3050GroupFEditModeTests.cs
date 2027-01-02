using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3050 group F: H5 <c>l2_4159_skill</c> absent from LineageSkillEffect.u — catalog returns Unresolved (fail-soft).
/// Skill 4144 reuses Interlude <c>skill.mm.4143</c> through <c>skill_visual_effect=[4614]</c> → skillgrp desc (group F → IL desc ref).
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupFEditModeTests
{
    static readonly (int SkillId, string ExpectedClassInMessage)[] GroupFUnresolvedSkills =
    {
        (4159, "l2_4159_skill"),
    };

    const int Skill4144ReferencedVisualId = 4614;
    const string Skill4144InterludeVisualKey = "skill.mm.4143";

    [Test]
    public void Mob_skill_4144_ready_via_interlude_skillgrp_desc_reference_to_skill_mm_4143()
    {
        SkillVisualResolution resolution =
            SkillVisualRuntime.Catalog().Resolve(4144, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceDesc, resolution.Source);
        Assert.AreEqual(Skill4144InterludeVisualKey, resolution.VisualKey);
        Assert.AreEqual(Skill4144ReferencedVisualId, resolution.ReferencedSkillId);
        var effectClasses = resolution.Actions.Select(a => a.EffectClass).ToList();
        CollectionAssert.Contains(effectClasses, "el_flame_strike_ra");
        CollectionAssert.Contains(effectClasses, "el_flame_strike_ta");
    }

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
        foreach ((int skillId, _) in GroupFUnresolvedSkills)
        {
            Assert.IsFalse(
                violations.Exists(v => v.Contains("skill=" + skillId) && v.Contains("new failure")),
                "skill " + skillId + " must not trip shrink guard:\n" + string.Join("\n", violations));
        }
    }

    static IEnumerable<TestCaseData> GroupFUnresolvedCases()
    {
        for (int i = 0; i < GroupFUnresolvedSkills.Length; i++)
        {
            (int skillId, string h5Class) = GroupFUnresolvedSkills[i];
            yield return new TestCaseData(skillId, h5Class).SetName("Skill_" + skillId);
        }
    }
}