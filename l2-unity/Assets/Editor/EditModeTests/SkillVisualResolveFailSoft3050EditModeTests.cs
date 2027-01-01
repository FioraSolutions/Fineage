using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3050: skills 4144/4159 have unresolved H5 placement rows — Resolve must fail soft (log once, no VFX)
/// and must not prevent mob cast body animation from running.
/// </summary>
public sealed class SkillVisualResolveFailSoft3050EditModeTests
{
    const int ObjectId = 930305001;
    const int TargetId = 930305002;
    const int CursedSeerNpcId = 21106;
    const int HitMs = 400;
    const int CastTimeMs = 60000;
    const string MonsterControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    SkillCastPipeline _prevPipeline;
    SkillExecutor _executor;
    SkillExecutor _prevExecutor;
    AnimationManager _animations;
    IAnimationManager _prevCtrlAnim;
    IAnimationManager _prevAnimPacket;
    IAnimationManager _prevServiceAnim;
    EffectManager _effects;
    EffectManager _prevEffects;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    GameObject _worldGo;
    readonly List<GameObject> _spawned = new List<GameObject>();

    static readonly FieldInfo MobSequencesField = typeof(MobSkillAnimgrpTable).GetField(
        "_sequences", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    sealed class RecordingCreatureController : IAnimationController
    {
        readonly Animator _animator;
        public RecordingCreatureController(Animator animator) => _animator = animator;
        public List<string> CrossFadedStates { get; } = new List<string>();
        public Animator GetAnimator() => _animator;
        public void CrossFadeInFixedTime(string stateName, float fixedDuration, int layer = 0) =>
            CrossFadedStates.Add(stateName);
        public void CrossFadeRestartInFixedTime(string stateName, float fixedDuration, int layer = 0) =>
            CrossFadedStates.Add(stateName);
        public void SnapToState(int stateHash, float normalizedTime = 0f) { }
        public void ToggleAnimationCrossFade(string name, float duration = 0.3f) { }
        public void SetBool(string name, bool value, string entityName = "") { }
        public void SetInt(string name, int value) { }
        public void ToggleAnimationTrigger(string name) { }
        public void ResetAnimationTrigger(string name) { }
        public string GetAnimatorName() =>
            _animator?.runtimeAnimatorController != null ? _animator.runtimeAnimatorController.name : null;
        public float GetEventTimeByName(AnimationClip clip, string eventName) => 0f;
        public bool GetBool(string name) => false;
        public int GetInt(string name) => 0;
        public void SetAnimatorSpeed(float value) { }
        public void SetEnabled(bool value) { }
        public void SetPAtkSpeed(float newAtkSpd) { }
        public event Action<string> OnAnimationFinished { add { } remove { } }
        public event Action<string> OnAnimationStartShoot { add { } remove { } }
        public event Action<string> OnAnimationStartHit { add { } remove { } }
        public event Action<string> OnAnimationFinishedHit { add { } remove { } }
    }

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
    }

    [SetUp]
    public void SetUp()
    {
        EntityActionSkill.EditModeClearBodySequenceLogDedupe();
        ClearLiveVisualHandles();
        _deliveredSkillIds.Clear();

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("skill-visual-3050-world");
        _spawned.Add(_worldGo);
        _world = _worldGo.AddComponent<World>();
        InjectWorldEntities(_world, _entities);
        ControllerPacketServices.Bind(gameWorld: _world);

        _animations = new AnimationManager();
        _prevCtrlAnim = ControllerPacketServices.Animations;
        _prevAnimPacket = AnimationPacketServices.Animations;
        _prevServiceAnim = ServicePacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
        AnimationPacketServices.Bind(animations: _animations);

        _effects = CreateEffectManager();
        _prevEffects = ServicePacketServices.Effects;
        ServicePacketServices.Bind(animations: _animations, effects: _effects);

        _resources = new SkillCastResourceRegistry();
        _pipeline = new SkillCastPipeline(_resources);
        _prevPipeline = typeof(SkillCastPipelinePacketServices).GetField(
            "_pipeline", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as SkillCastPipeline;
        SkillCastPipelinePacketServices.Bind(_pipeline);
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _deliveredSkillIds.Add(skill);

        _prevExecutor = SkillExecutorPacketServices.Executor;
        var execGo = new GameObject("skill-visual-3050-executor");
        _spawned.Add(execGo);
        _executor = execGo.AddComponent<SkillExecutor>();
        SkillExecutorPacketServices.Bind(_executor);

        var targetGo = new GameObject("target");
        _spawned.Add(targetGo);
        var target = targetGo.AddComponent<UserEntity>();
        target.Identity = new EntityIdentity { Id = TargetId };
        target.Appearance = new Appearance { CollisionHeight = 24f };
        target.Status = new Status();
        target.Status.SetHp(100);
        _entities.TryRegisterUser(TargetId, target);

        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

    readonly List<int> _deliveredSkillIds = new List<int>();

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        SkillExecutorPacketServices.Bind(_prevExecutor);
        SkillCastPipelinePacketServices.Bind(_prevPipeline);
        ServicePacketServices.Bind(animations: _prevServiceAnim, effects: _prevEffects);
        AnimationPacketServices.Bind(animations: _prevAnimPacket);
        ControllerPacketServices.Bind(animations: _prevCtrlAnim, gameWorld: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
        ClearLiveVisualHandles();
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _spawned.Clear();
    }

    [TestCase(4144)]
    [TestCase(4159)]
    public void Resolve_fail_soft_returns_unresolved_not_throw(int skillId)
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(skillId, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Unresolved, resolution.Status);
        Assert.Greater(resolution.MissingAssets.Count, 0);
    }

    [TestCase(4144)]
    [TestCase(4159)]
    public void Dispatch_logs_one_unresolved_error_and_spawns_no_vfx(int skillId)
    {
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] skillId=" + skillId + ".*unresolved"));
        var go = new GameObject("dispatch-caster-" + skillId);
        try
        {
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = ObjectId, NpcId = CursedSeerNpcId };
            Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, 1);
            Assert.NotNull(row, "skillgrp row for " + skillId);
            GameObject root = SkillVisualEffectDispatch.PlayFromSkillReturning(
                monster, row, monster.GetMagicCastData());
            Assert.IsNull(root, "unresolved placement must not spawn a VFX root");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }

        LogAssert.NoUnexpectedReceived();
    }

    [TestCase(4144)]
    [TestCase(4159)]
    public void Creature_cast_logs_once_starts_session_and_crossfades_body(int skillId)
    {
        InjectMobBodySequence(CursedSeerNpcId, skillId, "atk01");
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisual\\] skillId=" + skillId + ".*unresolved"));

        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        Assert.NotNull(controllerAsset);
        (MonsterEntity monster, RecordingCreatureController rec) =
            SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);

        var entry = new EntityActionSkill(new L2PawnYaw());
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, TargetId, skillId, 1, HitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        entry.Enter(monster, use);

        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "cast session must open despite unresolved visuals");
        Assert.Contains(MonsterAnim.Atk01, rec.CrossFadedStates, "mob body sequence must still crossfade");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        LogAssert.NoUnexpectedReceived();
    }

    static void InjectMobBodySequence(int npcId, int skillId, string sequence)
    {
        Assert.IsNotNull(MobSequencesField, "_sequences");
        var dict = MobSequencesField.GetValue(MobSkillAnimgrpTable.Instance) as Dictionary<long, string>;
        Assert.NotNull(dict);
        long key = ((long)(uint)npcId << 32) | (uint)skillId;
        dict[key] = sequence;
    }

    (MonsterEntity Monster, RecordingCreatureController Controller) SpawnMonster(
        int objectId, int npcId, RuntimeAnimatorController controllerAsset)
    {
        var root = new GameObject("monster-" + objectId);
        _spawned.Add(root);
        var monster = root.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId, NpcId = npcId };
        monster.Status = new Status();
        monster.Status.SetHp(100);
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controllerAsset;
        var recording = new RecordingCreatureController(animator);
        _animations.RegisterController(objectId, recording, monster);
        _entities.RegisterNpc(objectId, monster);
        return (monster, recording);
    }

    static EffectManager CreateEffectManager()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");
        var fxGo = new GameObject("skill-visual-3050-fx");
        fxGo.SetActive(false);
        var manager = fxGo.AddComponent<EffectManager>();
        manager.database = database;
        fxGo.SetActive(true);
        return manager;
    }

    static void InjectWorldEntities(World world, WorldEntityRegistry<Entity> entities)
    {
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field?.SetValue(world, entities);
    }

    static void ClearLiveVisualHandles() =>
        (LiveByCastIdField?.GetValue(null) as System.Collections.IDictionary)?.Clear();
}