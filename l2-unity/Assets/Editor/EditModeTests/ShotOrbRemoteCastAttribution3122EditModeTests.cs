using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3122 — remote MagicSkillUse must keep audio-before-pipeline ledger order so RELEASE orb force has castGen.</summary>
public sealed class ShotOrbRemoteCastAttribution3122EditModeTests
{
    const int MonsterId = 3_122_001;
    const int RemoteUserId = 3_122_002;
    const int SummonId = 3_122_003;
    const int LocalHeroId = 3_122_004;
    const int TargetId = 3_122_099;
    const int SkillWind = 1177;
    const int SkillSecond = 1178;
    /// <summary>Cursed Watchman (playtest #3122).</summary>
    const int SkillCursedWatchman4038 = 4038;
    /// <summary>Mirage the Unicorn Mega Storm Strike (playtest #3122).</summary>
    const int SkillMirage4261 = 4261;
    const int HitMs = 1500;
    const int CastTimeMs = 60_000;

    static readonly AudioClip StubClip = AudioClip.Create("shotorb-3122-stub", 4410, 1, 44100, false);

    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    EntityActionMachine _actions;
    AnimationManager _animations;
    SkillCastPipeline _pipeline;
    SkillExecutor _executor;
    PlayerEntity _previousLocal;

    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();

    Action<float, Action> _prevDelayed;
    Action<float, Action> _prevDelayedScaled;
    Func<string, AudioClip> _prevLoad;
    object _prevPipeline;
    SkillExecutor _prevExecutor;
    IAnimationManager _prevAnimPacket;
    IAnimationManager _prevCtrlAnim;
    CombatFacingService _facing;
    CombatFacingService _prevFacing;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    [OneTimeSetUp]
    public void BindTables()
    {
        EditModeSkillgrp.Bind();
        MethodInfo ensureGrp = typeof(SkillCastSound).GetMethod(
            "EnsureGrpLoaded", BindingFlags.Static | BindingFlags.NonPublic);
        ensureGrp?.Invoke(null, null);
    }

    [SetUp]
    public void SetUp()
    {
        _prevFacing = PeekBoundFacing();
        ClearCombatFacingLocator();
        var facingGo = new GameObject("shotorb-3122-facing");
        _spawned.Add(facingGo);
        _facing = facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(_facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: _facing);

        _delayed.Clear();
        EditModeCastSoundScheduleHarness.WireDelayedCapture(_delayed, out _prevDelayedScaled, out _prevDelayed);
        _prevLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = _ => StubClip;

        _entities = new WorldEntityRegistry<Entity>();
        var worldGo = new GameObject("shotorb-3122-world");
        _spawned.Add(worldGo);
        _world = worldGo.AddComponent<World>();
        InjectWorldField(_world, "_entities", _entities);

        _animations = new AnimationManager();
        _prevAnimPacket = AnimationPacketServices.Animations;
        _prevCtrlAnim = ControllerPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _animations);
        ControllerPacketServices.Bind(gameWorld: _world, animations: _animations);

        _actions = new EntityActionMachine(null, null, _animations, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        var playerApply = new PlayerWorldApply();
        _apply = new WorldPacketApply(
            null, null, playerApply, new NpcWorldApply(null, _actions), new MonsterWorldApply(_actions),
            new UserWorldApply(_actions), null, null, null);
        WorldApplyPacketServices.Bind(gameWorld: _world, worldApply: _apply);

        _pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        _prevPipeline = typeof(SkillCastPipelinePacketServices).GetField(
            "_pipeline", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        SkillCastPipelinePacketServices.Bind(_pipeline);

        var execGo = new GameObject("shotorb-3122-executor");
        _spawned.Add(execGo);
        _executor = execGo.AddComponent<SkillExecutor>();
        _prevExecutor = SkillExecutorPacketServices.Executor;
        SkillExecutorPacketServices.Bind(_executor);

        _previousLocal = DomainPacketServices.LocalPlayer;
        var target = SpawnUser(TargetId, "target");
        target.transform.position = new Vector3(4f, 0f, 2f);

        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

    [TearDown]
    public void TearDown()
    {
        EditModeCastSoundScheduleHarness.RestoreDelayedCapture(_prevDelayedScaled, _prevDelayed);
        InterludeSfxBridge.LoadClip = _prevLoad;
        SkillCastPipelinePacketServices.Bind(_prevPipeline as SkillCastPipeline);
        SkillExecutorPacketServices.Bind(_prevExecutor);
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
        AnimationPacketServices.Bind(animations: _prevAnimPacket);
        ControllerPacketServices.Bind(animations: _prevCtrlAnim, gameWorld: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        RestoreFacing(_prevFacing);
        ClearCombatFacingLocator();
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _spawned.Clear();
    }

    static void InjectWorldField(World world, string fieldName, object value)
    {
        FieldInfo field = typeof(World).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        field?.SetValue(world, value);
    }

    static CombatFacingService PeekBoundFacing() =>
        (CombatFacingService)typeof(CombatPacketServices)
            .GetField("_facing", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);

    static void RestoreFacing(CombatFacingService previous)
    {
        if (previous != null)
            CombatPacketServices.Bind(facing: previous);
        else
            typeof(CombatPacketServices).GetField("_facing", BindingFlags.Static | BindingFlags.NonPublic)
                ?.SetValue(null, null);
    }

    static void ClearCombatFacingLocator()
    {
        FieldInfo instField = typeof(CombatFacingService).GetField(
            "_instance", BindingFlags.Static | BindingFlags.NonPublic);
        var stale = instField?.GetValue(null) as CombatFacingService;
        instField?.SetValue(null, null);
        if (stale != null && stale.gameObject != null)
            UnityEngine.Object.DestroyImmediate(stale.gameObject);
    }

    MagicSkillUseDto Use(int casterId, int skillId, int hitMs = HitMs)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(casterId, TargetId, skillId, 1, hitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    MonsterEntity SpawnMonster(int objectId)
    {
        var go = new GameObject("monster-" + objectId);
        _spawned.Add(go);
        var monster = go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId, NpcId = 21106 };
        monster.Status = new Status();
        monster.Status.SetHp(100);
        monster.Appearance = new Appearance { CollisionHeight = 24f };
        _animations.RegisterController(
            objectId,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MMagic"),
            monster);
        _entities.RegisterNpc(objectId, monster);
        return monster;
    }

    UserEntity SpawnUser(int objectId, string name)
    {
        var go = new GameObject(name + "-" + objectId);
        _spawned.Add(go);
        var user = go.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = objectId };
        user.Status = new Status();
        user.Status.SetHp(100);
        user.Appearance = new Appearance { CollisionHeight = 24f };
        _animations.RegisterController(
            objectId,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MMagic"),
            user);
        _entities.TryRegisterUser(objectId, user);
        return user;
    }

    PlayerEntity SpawnLocalHero(int objectId)
    {
        var go = new GameObject("hero-" + objectId);
        _spawned.Add(go);
        var hero = go.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = objectId };
        hero.Status = new Status();
        hero.Status.SetHp(100);
        hero.Appearance = new Appearance { CollisionHeight = 24f };
        _animations.RegisterController(
            objectId,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MMagic"),
            hero);
        _entities.RegisterPlayer(objectId, hero);
        DomainPacketServices.Bind(localPlayer: hero);
        return hero;
    }

    void Dispatch(MagicSkillUseDto dto) => _apply.MagicSkillUse(dto);

    static ulong PipelineGenerationOf(int casterId) =>
        SkillCastEndLedger.CurrentOf(casterId)?.PipelineGeneration ?? 0;

    [Test]
    public void Superseded_session_end_scoped_by_generation_does_not_clear_new_cast_audio()
    {
        SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        ulong firstGen = PipelineGenerationOf(MonsterId);
        Dispatch(Use(MonsterId, SkillSecond));
        ulong secondGen = PipelineGenerationOf(MonsterId);
        Assert.AreNotEqual(firstGen, secondGen);

        _pipeline.OnCastRunEnded(MonsterId, firstGen, SkillWind, SkillRunEnd.Completed);
        Assert.IsTrue(SkillCastEndLedger.HasUnendedAudioCast(MonsterId));
        Assert.AreEqual(secondGen, PipelineGenerationOf(MonsterId));
    }

    [Test]
    public void WorldPacketApply_monster_cast_binds_pipeline_generation()
    {
        SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(MonsterId));
    }

    [Test]
    public void WorldPacketApply_remote_user_cast_binds_pipeline_generation()
    {
        SpawnUser(RemoteUserId, "remote-user");
        Dispatch(Use(RemoteUserId, SkillWind));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(RemoteUserId));
    }

    [Test]
    public void WorldPacketApply_summon_cast_binds_pipeline_generation()
    {
        SpawnUser(SummonId, "summon-pet");
        Dispatch(Use(SummonId, SkillWind));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(SummonId));
    }

    [Test]
    public void WorldPacketApply_monster_no_body_skill_4038_binds_pipeline_generation()
    {
        SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillCursedWatchman4038));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(MonsterId));
    }

    [Test]
    public void WorldPacketApply_summon_no_body_skill_4261_binds_pipeline_generation()
    {
        SpawnUser(SummonId, "mirage-summon");
        Dispatch(Use(SummonId, SkillMirage4261));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(SummonId));
    }

    [Test]
    public void Scheduled_release_timer_after_dispatch_monster_does_not_log_missing_attribution()
    {
        MonsterEntity monster = SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        Assert.AreNotEqual(0UL, PipelineGenerationOf(MonsterId));
        Assert.Greater(_delayed.Count, 0, "remote cast must schedule SFX release backup");

        LogAssert.NoUnexpectedReceived();
        for (int i = 0; i < _delayed.Count; i++)
            _delayed[i].action?.Invoke();
    }

    [Test]
    public void WorldPacketApply_two_casts_supersede_without_wiping_new_pipeline_generation()
    {
        SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        ulong firstGen = PipelineGenerationOf(MonsterId);
        Assert.AreNotEqual(0UL, firstGen);

        Dispatch(Use(MonsterId, SkillSecond));
        ulong secondGen = PipelineGenerationOf(MonsterId);
        Assert.AreNotEqual(0UL, secondGen);
        Assert.AreNotEqual(firstGen, secondGen);
        Assert.IsTrue(SkillCastEndLedger.HasUnendedAudioCast(MonsterId));

        SkillCastEndLedger.CastEndRecord oldRecord = SkillCastEndLedger.ForPipelineCast(MonsterId, firstGen);
        Assert.IsNotNull(oldRecord);
        Assert.IsTrue(oldRecord.Ended, "superseded cast is ended on the ledger");
        Assert.AreEqual(secondGen, PipelineGenerationOf(MonsterId));
    }

    [Test]
    public void WorldPacketApply_cancel_before_hit_cleans_audio_ledger()
    {
        SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        Assert.IsTrue(SkillCastEndLedger.HasUnendedAudioCast(MonsterId));
        _apply.MagicSkillCanceled(MagicSkillCanceledDto.FromNet(MonsterId));
        Assert.IsFalse(SkillCastEndLedger.HasUnendedAudioCast(MonsterId));
    }

    [Test]
    public void WorldPacketApply_dead_monster_does_not_schedule_cast_audio()
    {
        MonsterEntity monster = SpawnMonster(MonsterId);
        monster.Status.SetHp(0);
        Dispatch(Use(MonsterId, SkillWind));
        Assert.IsNull(SkillCastEndLedger.CurrentOf(MonsterId));
    }

    [Test]
    public void Apply_before_sound_contract_clears_pipeline_generation()
    {
        MonsterEntity monster = SpawnMonster(MonsterId);
        MagicSkillUseDto dto = Use(MonsterId, SkillWind);
        SkillCastPipelinePacketServices.Pipeline.PrepareIncomingCast(dto);
        new EntityActionSkill(new L2PawnYaw()).Enter(monster, dto);
        ulong afterApply = PipelineGenerationOf(MonsterId);
        Assert.AreNotEqual(0UL, afterApply);

        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastEndLedger\\] BeginAudioCast overwrote active"));
        SkillCastSound.OnMagicSkillUse(monster, dto);
        Assert.AreEqual(0UL, PipelineGenerationOf(MonsterId), "wrong order must reproduce #3122");
    }

    [Test]
    public void RELEASE_after_WorldPacketApply_monster_does_not_log_missing_attribution()
    {
        MonsterEntity monster = SpawnMonster(MonsterId);
        Dispatch(Use(MonsterId, SkillWind));
        ulong gen = PipelineGenerationOf(MonsterId);
        Assert.AreNotEqual(0UL, gen);

        LogAssert.NoUnexpectedReceived();
        SkillCastSound.PlayReleaseForTests(MonsterId, monster, "", "", "timer");
    }

    [Test]
    public void Local_hero_contract_audio_before_pipeline_bind_unchanged()
    {
        PlayerEntity hero = SpawnLocalHero(LocalHeroId);
        MagicSkillUseDto dto = Use(LocalHeroId, SkillWind);
        SkillCastSound.OnMagicSkillUse(hero, dto);
        dto.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(LocalHeroId, 1)));
        SkillExecutionPlan plan = _executor.ExecuteCast(
            dto, hero, SkillPlanKind.Magic, SkillExecutionPlanResolver.CastComboOf(dto), null, out _);
        Assert.IsNotNull(plan);
        Assert.AreNotEqual(0UL, PipelineGenerationOf(LocalHeroId));
    }
}