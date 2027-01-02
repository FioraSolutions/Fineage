using NUnit.Framework;

/// <summary>Refs #2982: generator launch-table attach, timing, and delay must match committed composites.</summary>
public sealed class L2EffectGeneratorLaunchAttach2982EditModeTests
{
    [Test]
    public void Skill_35_explosion_parts_use_hit_time_and_target_center()
    {
        var planned = new L2EffectGeneratorFolderBuilder.PlannedFolder
        {
            ClassName = "m_u006_d",
            FolderName = "m_u006_d",
            Suffix = string.Empty,
        };
        Assert.IsTrue(
            L2EffectSkillLaunchTable.TryFindRow(35, "m_u006_d", out L2EffectSkillLaunchTable.LaunchRow dRow),
            "launch row m_u006_d");
        Assert.IsTrue(
            L2EffectSkillLaunchTable.TryFindRow(35, "m_u006_e", out L2EffectSkillLaunchTable.LaunchRow eRow),
            "launch row m_u006_e");

        CompositePart dPart = L2EffectSkillLaunchTable.CreateV2Part(planned, dRow, hasProjectileCompanion: false);
        CompositePart ePart = L2EffectSkillLaunchTable.CreateV2Part(planned, eRow, hasProjectileCompanion: false);

        Assert.IsInstanceOf<IndependentEffectPart>(dPart);
        Assert.IsInstanceOf<IndependentEffectPart>(ePart);
        Assert.AreEqual(CompositePartSpawnTiming.OnHitTime, dPart.spawnTiming);
        Assert.AreEqual(CompositePartSpawnTiming.OnHitTime, ePart.spawnTiming);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, dPart.spawnAttachmentPoint);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, ePart.spawnAttachmentPoint);
    }

    [Test]
    public void Outbound_projectile_companion_maps_explosion_to_hit_collider_and_world_hit()
    {
        var planned = new L2EffectGeneratorFolderBuilder.PlannedFolder
        {
            ClassName = "m_u006_d",
            FolderName = "m_u006_d",
            Suffix = string.Empty,
        };
        Assert.IsTrue(L2EffectSkillLaunchTable.TryFindRow(7, "m_u006_d", out L2EffectSkillLaunchTable.LaunchRow row));

        CompositePart part = L2EffectSkillLaunchTable.CreateV2Part(planned, row, hasProjectileCompanion: true);
        Assert.IsInstanceOf<IndependentEffectPart>(part);
        Assert.AreEqual(CompositePartSpawnTiming.OnHitCollider, part.spawnTiming);
        Assert.AreEqual(EffectAttachmentPoint.WorldHitPoint, part.spawnAttachmentPoint);
    }

    [Test]
    public void Vampiric_1090_casting_m_u003_a_uses_caster_center()
    {
        var planned = new L2EffectGeneratorFolderBuilder.PlannedFolder
        {
            ClassName = "m_u003_a",
            FolderName = "m_u003_a",
            Suffix = "_a",
        };
        Assert.IsTrue(
            L2EffectSkillLaunchTable.TryFindRow(1090, "m_u003_a", out L2EffectSkillLaunchTable.LaunchRow row));

        CompositePart part = L2EffectSkillLaunchTable.CreateV2Part(planned, row, hasProjectileCompanion: false);
        Assert.IsInstanceOf<StationaryPart>(part);
        Assert.AreEqual(EffectAttachmentPoint.CasterCenter, part.spawnAttachmentPoint);
    }

    [Test]
    public void Berserker_1062_curse_poison_ta_carries_launch_spawn_delay()
    {
        Assert.IsTrue(
            L2EffectSkillLaunchTable.TryFindRow(1062, "bl_curse_poison_ta", out L2EffectSkillLaunchTable.LaunchRow row));
        Assert.IsTrue(row.HasSpawnDelay, "ShotAction row must expose spawn_delay from skill-effects.tsv");
        Assert.AreEqual(0.5f, row.SpawnDelay, 0.001f);

        var planned = new L2EffectGeneratorFolderBuilder.PlannedFolder
        {
            ClassName = "bl_curse_poison_ta",
            FolderName = "bl_curse_poison_ta",
            Suffix = "_ta",
        };
        CompositePart part = L2EffectSkillLaunchTable.CreateV2Part(planned, row, hasProjectileCompanion: false);
        Assert.AreEqual(0.5f, part.spawnDelaySeconds, 0.001f);
    }
}