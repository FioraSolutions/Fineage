using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2260: EntitySpawn mandatory MAtkSpd and PAtkSpd land on Stats without silent zeroing.</summary>
public sealed class EntitySpawnCombatStatsApplyEditModeTests
{
    [Test]
    public void MandatoryPAtkSpd_sets_PAtkRealSpeed_twin()
    {
        var stats = new PlayerStats();
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(stats, 9001, 420);
        Assert.AreEqual(420, stats.PAtkSpd);
        Assert.AreEqual(420f, stats.BasePAtkSpeed);
        Assert.AreEqual(420, stats.PAtkRealSpeed);
    }

    [Test]
    public void MandatoryMAtkSpd_sets_cast_speed()
    {
        var stats = new PlayerStats();
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(stats, 9002, 333);
        Assert.AreEqual(333, stats.MAtkSpd);
    }

    [Test]
    public void Zero_or_negative_MAtkSpd_leaves_stat_untouched()
    {
        var stats = new PlayerStats { MAtkSpd = 11 };
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: missing MAtkSpd for objectId=9003"));
        EntitySpawnCombatStatsApply.ApplyMandatoryMAtkSpd(stats, 9003, 0);
        Assert.AreEqual(11, stats.MAtkSpd);
    }

    [Test]
    public void Zero_PAtkSpd_leaves_prior_values()
    {
        var stats = new PlayerStats { PAtkSpd = 200, PAtkRealSpeed = 200 };
        LogAssert.Expect(LogType.Error, new Regex("EntitySpawn: missing PAtkSpd for objectId=9004"));
        EntitySpawnCombatStatsApply.ApplyMandatoryPAtkSpd(stats, 9004, -1);
        Assert.AreEqual(200, stats.PAtkSpd);
        Assert.AreEqual(200, stats.PAtkRealSpeed);
    }
}