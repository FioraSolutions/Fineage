using NUnit.Framework;
using UnityEngine;

/// <summary>#3179: NpcInfo speed refresh keeps Unity m/s in sync with wire RunReal/Walk (pool reuse, buff/debuff).</summary>
public sealed class MonsterSpawnerNpcInfoSpeed3179EditModeTests
{
    MonsterSpawner _spawner;
    GameObject _go;
    MonsterEntity _mob;

    [SetUp]
    public void SetUp()
    {
        _spawner = new MonsterSpawner(null, null, null);
        _go = new GameObject("pooled-mob");
        _mob = _go.AddComponent<MonsterEntity>();
        _mob.Identity = new EntityIdentity { Id = 317_950, EntityType = EntityType.Monster };
        _mob.Stats = new Stats();
    }

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    static float ExpectedUnityRun(float runReal) =>
        StatsConverterPacketServices.Converter.ConvertStat(Stat.SPEED, runReal);

    static NpcInfoDto WireSpeeds(float runReal, float walkReal, bool running = true)
    {
        var dto = new NpcInfoDto();
        dto.Identity.IsRunning = running;
        dto.Stats.RunRealSpeed = runReal;
        dto.Stats.WalkRealSpeed = walkReal;
        dto.Stats.PAtkRealSpeed = 333;
        return dto;
    }

    [Test]
    public void UpdateInfo_resyncs_stale_nonzero_UnitySpeed_from_pooled_checkout()
    {
        _mob.Stats.RunRealSpeed = 120f;
        _mob.Stats.WalkRealSpeed = 40f;
        _mob.Stats.UnitySpeedRun = ExpectedUnityRun(40f);
        _mob.Stats.UnitySpeedWalking = ExpectedUnityRun(20f);

        _spawner.UpdateInfo(_mob, WireSpeeds(120f, 40f));

        Assert.AreEqual(ExpectedUnityRun(120f), _mob.Stats.UnitySpeedRun, 0.001f);
        Assert.AreEqual(ExpectedUnityRun(40f), _mob.Stats.UnitySpeedWalking, 0.001f);
    }

    [Test]
    public void EnsureUnityLocomotionSpeedsFromReal_refreshes_after_run_slow_debuff_on_stats_only()
    {
        _mob.Stats.RunRealSpeed = 60f;
        _mob.Stats.WalkRealSpeed = 40f;
        _mob.Stats.UnitySpeedRun = ExpectedUnityRun(120f);
        _mob.Stats.UnitySpeedWalking = ExpectedUnityRun(40f);

        MovementGaitApply.EnsureUnityLocomotionSpeedsFromReal(_mob);

        Assert.AreEqual(ExpectedUnityRun(60f), _mob.Stats.UnitySpeedRun, 0.001f);
        Assert.AreEqual(ExpectedUnityRun(40f), _mob.Stats.UnitySpeedWalking, 0.001f);
    }

    [Test]
    public void EnsureUnityLocomotionSpeedsFromReal_refreshes_after_run_haste_buff_on_stats_only()
    {
        _mob.Stats.RunRealSpeed = 180f;
        _mob.Stats.WalkRealSpeed = 40f;
        _mob.Stats.UnitySpeedRun = ExpectedUnityRun(120f);
        _mob.Stats.UnitySpeedWalking = ExpectedUnityRun(40f);

        MovementGaitApply.EnsureUnityLocomotionSpeedsFromReal(_mob);

        Assert.AreEqual(ExpectedUnityRun(180f), _mob.Stats.UnitySpeedRun, 0.001f);
    }

    [Test]
    public void ApplyMoveState_path_refreshes_stale_unity_before_chase_gait()
    {
        _mob.Stats.RunRealSpeed = 120f;
        _mob.Stats.UnitySpeedRun = 0f;
        _mob.Running = false;

        MovementGaitApply.Apply(_mob, running: true);

        Assert.IsTrue(_mob.Running);
        Assert.Greater(_mob.Stats.UnitySpeedRun, 0.5f);
        Assert.AreEqual(ExpectedUnityRun(120f), _mob.Stats.UnitySpeedRun, 0.001f);
    }
}