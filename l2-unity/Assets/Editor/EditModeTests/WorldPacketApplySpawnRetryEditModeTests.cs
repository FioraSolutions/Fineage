using NUnit.Framework;

public sealed class WorldPacketApplySpawnRetryEditModeTests
{
    [Test]
    public void ScheduleNpcSpawnRetry_increments_counter_for_valid_request()
    {
        WorldPacketApply.NpcSpawnRetryScheduleCount = 0;
        var apply = new WorldPacketApply(null, null, null, null, null, null, null, null);
        apply.ScheduleNpcSpawnRetry(new NpcSpawnRequest
        {
            Identity = new EntityIdentity { Id = 9001, NpcId = 20001 },
            Npcgrp = new Npcgrp { Mesh = "LineageMonsters.gremlin_m00" },
        });
        Assert.AreEqual(1, WorldPacketApply.NpcSpawnRetryScheduleCount);
    }

    [Test]
    public void ScheduleNpcSpawnRetry_ignores_null_identity()
    {
        WorldPacketApply.NpcSpawnRetryScheduleCount = 0;
        var apply = new WorldPacketApply(null, null, null, null, null, null, null, null);
        apply.ScheduleNpcSpawnRetry(null);
        apply.ScheduleNpcSpawnRetry(new NpcSpawnRequest());
        Assert.AreEqual(0, WorldPacketApply.NpcSpawnRetryScheduleCount);
    }
}