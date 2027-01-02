using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3004: owned summons (creature cast path) turn toward the skill target when a cast session starts
/// (<see cref="SkillCastProductionFacing.BeginCast"/> via <see cref="SkillCastPipeline.OnCastPlanned"/>).
/// </summary>
public sealed class SummonCreatureCastFacingEditModeTests
{
    const int SummonId = 3_004_001;
    const int MobTargetId = 3_004_002;
    const int WolfNpcId = 12077;
    const int WindStrike = 1177;
    const int HitMs = 1500;
    const int CastTimeMs = 60000;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    readonly List<GameObject> _spawned = new List<GameObject>();

    WorldEntityRegistry<Entity> _entities;
    World _world;
    AnimationManager _animations;
    SkillCastPipeline _pipeline;
    SkillCastPipeline _prevPipeline;
    SkillExecutor _executor;
    SkillExecutor _prevExecutor;
    CombatFacingService _facing;
    CombatFacingService _prevFacing;
    IAnimationManager _prevCtrlAnim;
    IAnimationManager _prevAnimPacket;
    EffectManager _prevEffects;

    [OneTimeSetUp]
    public void LoadSkillgrp()
    {
        EditModeSkillgrp.Bind();
        Assert.IsNotNull(TablePacketServices.SkillGrps.GetSkill(WindStrike, 1), "precondition: Wind Strike in skillgrp");
    }

    [OneTimeTearDown]
    public void UnbindSkillgrp() => SkillgrpTable.Unbind();

    [SetUp]
    public void SetUp()
    {
        EntityActionSkill.EditModeClearBodySequenceLogDedupe();

        _prevFacing = PeekBoundFacing();
        ClearCombatFacingLocator();
        var facingGo = new GameObject("summon-cast-facing-service");
        _spawned.Add(facingGo);
        _facing = facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(_facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: _facing);

        _entities = new WorldEntityRegistry<Entity>();
        var worldGo = new GameObject("summon-cast-facing-world");
        _spawned.Add(worldGo);
        _world = worldGo.AddComponent<World>();
        InjectWorldEntities(_world, _entities);
        ControllerPacketServices.Bind(gameWorld: _world);

        _animations = new AnimationManager();
        _prevCtrlAnim = ControllerPacketServices.Animations;
        _prevAnimPacket = AnimationPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
        AnimationPacketServices.Bind(animations: _animations);

        EffectManager effects = CreateEffectManager();
        _prevEffects = ServicePacketServices.Effects;
        ServicePacketServices.Bind(animations: _animations, effects: effects);

        _pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        _prevPipeline = typeof(SkillCastPipelinePacketServices).GetField(
            "_pipeline", InstanceNonPublic | BindingFlags.Static)?.GetValue(null) as SkillCastPipeline;
        SkillCastPipelinePacketServices.Bind(_pipeline);

        _prevExecutor = SkillExecutorPacketServices.Executor;
        var execGo = new GameObject("summon-cast-facing-executor");
        _spawned.Add(execGo);
        _executor = execGo.AddComponent<SkillExecutor>();
        SkillExecutorPacketServices.Bind(_executor);

        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

    [TearDown]
    public void TearDown()
    {
        SkillExecutorPacketServices.Bind(_prevExecutor);
        SkillCastPipelinePacketServices.Bind(_prevPipeline);
        ServicePacketServices.Bind(animations: null, effects: _prevEffects);
        AnimationPacketServices.Bind(animations: _prevAnimPacket);
        ControllerPacketServices.Bind(animations: _prevCtrlAnim, gameWorld: null);
        RestoreFacing(_prevFacing);
        ClearCombatFacingLocator();
        ControllerPacketServices.EditorClearGameWorldBinding();
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();

        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
    }

    [Test]
    public void Owned_summon_creature_cast_turns_toward_mob_target_and_opens_pipeline_session()
    {
        MonsterEntity summon = SpawnOwnedSummon(Vector3.zero);
        MonsterEntity mob = SpawnMobTarget(new Vector3(8f, 0f, 0f));
        RegisterMinimalAnimator(summon);

        MagicSkillUseDto use = Use(SummonId, MobTargetId, HitMs);
        var entry = new EntityActionSkill(new L2PawnYaw());
        entry.Enter(summon, use);

        Assert.IsTrue(
            _pipeline.HasLiveCast(SummonId),
            "body-less creature casts must open a unified cast session (#3044), not skip OnCastPlanned");
        Assert.IsTrue(_facing.HasFollow(SummonId), "magic cast must follow the mob target through hit time");

        StepFacing(0.75f);
        Assert.AreEqual(90f, Yaw(summon.transform), 1f, "summon yaws toward +X mob target");
        Assert.AreSame(mob, summon.ActionSlot.Target);
    }

    static MagicSkillUseDto Use(int casterId, int targetId, int hitMs)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(casterId, targetId, WindStrike, 1, hitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    MonsterEntity SpawnOwnedSummon(Vector3 pos)
    {
        var go = new GameObject("owned-summon");
        go.transform.position = pos;
        _spawned.Add(go);
        var summon = go.AddComponent<MonsterEntity>();
        summon.Identity = new EntityIdentity { Id = SummonId, NpcId = WolfNpcId, Owned = true };
        summon.Status = new Status();
        summon.Status.SetHp(100);
        _entities.RegisterNpc(SummonId, summon);
        return summon;
    }

    MonsterEntity SpawnMobTarget(Vector3 pos)
    {
        var go = new GameObject("mob-target");
        go.transform.position = pos;
        _spawned.Add(go);
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = MobTargetId, NpcId = CursedSeerStandInNpcId };
        mob.Status = new Status();
        mob.Status.SetHp(100);
        _entities.RegisterNpc(MobTargetId, mob);
        return mob;
    }

    const int CursedSeerStandInNpcId = 21106;

    void RegisterMinimalAnimator(MonsterEntity summon)
    {
        var animator = summon.gameObject.AddComponent<Animator>();
        var stub = new MinimalCreatureController(animator);
        _animations.RegisterController(SummonId, stub, summon);
    }

    void StepFacing(float deltaSeconds)
    {
        PawnFacingTracker tracker = TrackerUnderTest();
        tracker.Step(deltaSeconds, 0, false);
    }

    PawnFacingTracker TrackerUnderTest()
    {
        PawnFacingTracker tracker = (PawnFacingTracker)typeof(CombatFacingService)
            .GetField("_tracker", InstanceNonPublic)?.GetValue(_facing);
        if (tracker == null)
        {
            tracker = (PawnFacingTracker)typeof(CombatFacingService)
                .GetProperty("Tracker", InstanceNonPublic)?.GetValue(_facing);
        }

        Assert.NotNull(tracker, "cast facing must register on CombatFacingService's tracker");
        return tracker;
    }

    static float Yaw(Transform t) => t.eulerAngles.y;

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        FieldInfo field = typeof(World).GetField("_entities", InstanceNonPublic);
        field?.SetValue(world, entities);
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
            Object.DestroyImmediate(stale.gameObject);
    }

    static EffectManager CreateEffectManager()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");
        var fxGo = new GameObject("summon-cast-facing-fx");
        fxGo.SetActive(false);
        var manager = fxGo.AddComponent<EffectManager>();
        manager.database = database;
        fxGo.SetActive(true);
        return manager;
    }

    sealed class MinimalCreatureController : IAnimationController
    {
        readonly Animator _animator;

        public MinimalCreatureController(Animator animator) => _animator = animator;

        public Animator GetAnimator() => _animator;
        public void CrossFadeInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void CrossFadeRestartInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void SnapToState(int stateHash, float normalizedTime = 0f) { }
        public void ToggleAnimationCrossFade(string name, float duration = 0.3f) { }
        public void SetBool(string name, bool value, string entityName = "") { }
        public void SetInt(string name, int value) { }
        public void ToggleAnimationTrigger(string name) { }
        public void ResetAnimationTrigger(string name) { }
        public string GetAnimatorName() => null;
        public float GetEventTimeByName(AnimationClip clip, string eventName) => 0f;
        public bool GetBool(string name) => false;
        public int GetInt(string name) => 0;
        public void SetAnimatorSpeed(float value) { }
        public void SetEnabled(bool value) { }
        public void SetPAtkSpeed(float newAtkSpd) { }
        public event System.Action<string> OnAnimationFinished { add { } remove { } }
        public event System.Action<string> OnAnimationStartShoot { add { } remove { } }
        public event System.Action<string> OnAnimationStartHit { add { } remove { } }
        public event System.Action<string> OnAnimationFinishedHit { add { } remove { } }
    }
}