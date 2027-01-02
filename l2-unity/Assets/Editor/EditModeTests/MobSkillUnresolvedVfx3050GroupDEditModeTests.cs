using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3050 group D: H5 <c>EtcEffect</c> / <c>bChangeHand</c> emitters without EffectClass are skipped; mob skills with
/// only those rows become Ready at level 1.
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupDEditModeTests
{
    static readonly int[] GroupDReadySkills =
    {
        4050, 4051, 4052, 4053, 4054, 4055, 4164, 4166, 5006, 5039, 5115, 5116,
    };

    const int Skill4165 = 4165;
    const string Skill4165Explosion = "el_ice_dagger_ta";

    const int Skill5006 = 5006;

    [TestCaseSource(nameof(GroupDReadyCases))]
    public void Mob_group_D_skill_is_ready_after_skipping_non_particle_h5_emitters(int skillId)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status, "skill " + skillId);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, resolution.Source, "skill " + skillId);
    }

    [Test]
    public void Skill_5006_is_ready_with_zero_particles_degenerate_h5_casting_row_skipped()
    {
        SkillVisualResolution resolution = Resolve(Skill5006);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, resolution.Source);
        Assert.AreEqual("l2_5006_skill", resolution.VisualKey);
        Assert.AreEqual(0, resolution.Actions.Count);
        Assert.AreEqual(0, resolution.MissingAssets.Count);
    }

    [Test]
    public void Skill_4165_is_ready_with_explosion_only_non_particle_casting_skipped()
    {
        SkillVisualResolution resolution = Resolve(Skill4165);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, resolution.Source);
        Assert.AreEqual("l2_4165_skill", resolution.VisualKey);
        Assert.AreEqual(1, resolution.Actions.Count);
        SkillVisualAction explosion = resolution.Actions[0];
        Assert.AreEqual("explosion", explosion.Phase);
        Assert.AreEqual(Skill4165Explosion, explosion.EffectClass);
        Assert.IsTrue(explosion.AssetPresent);
    }

    static IEnumerable<TestCaseData> GroupDReadyCases()
    {
        for (int i = 0; i < GroupDReadySkills.Length; i++)
        {
            int skillId = GroupDReadySkills[i];
            yield return new TestCaseData(skillId).SetName("Skill_" + skillId);
        }
    }

    static SkillVisualResolution Resolve(int skillId) =>
        SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
}