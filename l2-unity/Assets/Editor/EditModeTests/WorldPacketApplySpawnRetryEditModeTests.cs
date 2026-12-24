using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public sealed class WorldPacketApplySpawnRetryEditModeTests
{
    WorldPacketApply _apply;

    [SetUp]
    public void SetUp() => _apply = new WorldPacketApply(null, null, null, null, null, null, null, null, null);

    [Test]
    public void ScheduleNpcSpawnRetry_stops_after_max_attempts()
    {
        var request = MakeRequest(7001);
        _apply.ScheduleNpcSpawnRetry(request);
        _apply.ScheduleNpcSpawnRetry(request);
        _apply.ScheduleNpcSpawnRetry(request);
        Assert.AreEqual(3, GetSpawnAttempts(7001));

        _apply.ScheduleNpcSpawnRetry(request);
        Assert.AreEqual(0, GetSpawnAttempts(7001), "fourth retry must drop the knownlist entry");
    }

    [Test]
    public void CancelNpcSpawnRetry_clears_queued_state()
    {
        var request = MakeRequest(7002);
        _apply.ScheduleNpcSpawnRetry(request);
        Assert.AreEqual(1, GetSpawnAttempts(7002));

        _apply.CancelNpcSpawnRetry(7002);
        Assert.AreEqual(0, GetSpawnAttempts(7002));

        _apply.ScheduleNpcSpawnRetry(request);
        Assert.AreEqual(1, GetSpawnAttempts(7002), "cancel resets attempt budget");
    }

    [Test]
    public void ScheduleNpcSpawnRetry_ignores_null_identity()
    {
        _apply.ScheduleNpcSpawnRetry(null);
        _apply.ScheduleNpcSpawnRetry(new NpcSpawnRequest());
        Assert.AreEqual(0, GetSpawnAttempts(0));
    }

    static NpcSpawnRequest MakeRequest(int objectId) => new NpcSpawnRequest
    {
        Identity = new EntityIdentity { Id = objectId, NpcId = 20001 },
        Npcgrp = new Npcgrp { Mesh = "LineageMonsters.gremlin_m00" },
    };

    int GetSpawnAttempts(int objectId)
    {
        FieldInfo field = typeof(WorldPacketApply).GetField(
            "_spawnAttempts",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var dict = (Dictionary<int, int>)field.GetValue(_apply);
        return dict.TryGetValue(objectId, out int attempts) ? attempts : 0;
    }
}