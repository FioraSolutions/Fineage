using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3027 PR1: creature magic cast session, presentation hold, visuals, and damage gate timing.</summary>
public sealed class MobMagicSkillCastPr1EditModeTests
{
    const int ObjectId = 930271;
    const int ObjectIdB = 930272;
    const int TargetId = 930273;
    const int CursedSeerNpcId = 21106;
    const int MobWindShackle = 4038;
    const int PlayerNoneAnimCast = 4038;
    const int HitMs = 400;
    const int CastTimeMs = 60000;
    const string MonsterControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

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
    readonly List<int> _delivered = new List<int>();
    readonly List<SkillRunEnd> _ends = new List<SkillRunEnd>();

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [OneTimeSetUp]
    public void LoadTables()
    {
        EditModeSkillgrp.Bind();
        MobSkillAnimgrpTable.Instance.Initialize();
        Assert.IsTrue(
            MobSkillAnimgrpTable.Instance.TryGetSequence(CursedSeerNpcId, MobWindShackle, out string seq),
            "precondition: 21106/4038 → atk01");
        Assert.AreEqual("atk01", seq);
    }

    [SetUp]
    public void SetUp()
    {
        _delivered.Clear();
        _ends.Clear();
        ClearLiveVisualHandles();

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("mob-cast-pr1-world");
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
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _delivered.Add(skill);

        var targetGo = new GameObject("target");
        _spawned.Add(targetGo);
        var target = targetGo.AddComponent<UserEntity>();
        target.Identity = new EntityIdentity { Id = TargetId };
        target.Appearance = new Appearance { CollisionHeight = 24f };
        target.Status = new Status();
        target.Status.SetHp(100);
        _entities.TryRegisterUser(TargetId, target);

        _prevExecutor = SkillExecutorPacketServices.Executor;
        var execGo = new GameObject("mob-cast-pr1-executor");
        _spawned.Add(execGo);
        _executor = execGo.AddComponent<SkillExecutor>();
        SkillExecutorPacketServices.Bind(_executor);
        _executor.OnAllAnimationFinished += (_, end, __) => _ends.Add(end);

        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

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

    static EffectManager CreateEffectManager()
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");
        var fxGo = new GameObject("mob-cast-pr1-fx");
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

    (MonsterEntity Monster, RecordingCreatureController Controller) SpawnMonster(
        int objectId, int npcId, RuntimeAnimatorController controllerAsset)
    {
        var root = new GameObject("monster-" + objectId);
        _spawned.Add(root);
        var monster = root.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId, NpcId = npcId };
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controllerAsset;
        var recording = new RecordingCreatureController(animator);
        _animations.RegisterController(objectId, recording, monster);
        _entities.RegisterNpc(objectId, monster);
        return (monster, recording);
    }

    MagicSkillUseDto Use(int casterId, int skillId, int hitMs, int targetId = TargetId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(casterId, targetId, skillId, 1, hitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    void EnterMonsterCast(MonsterEntity monster, MagicSkillUseDto use)
    {
        use.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(monster.Identity.Id, 1)));
        var entry = new EntityActionSkill(new L2PawnYaw());
        entry.Enter(monster, use);
    }

    SkillExecutionPlan ExecutePlayerBodyLess(MagicSkillUseDto use, PlayerEntity caster, out System.Threading.Tasks.Task run)
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(use.SkillId, use.SkillLvl);
        use.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(caster.Identity.Id, 1)));
        return _executor.ExecuteCast(
            use, caster, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null,
            out run);
    }

    static int LiveVisualCount()
    {
        var dict = LiveByCastIdField?.GetValue(null) as IDictionary;
        return dict?.Count ?? 0;
    }

    static bool TryGetLiveVisualRoot(ulong generation, int casterId, out GameObject root)
    {
        root = null;
        var dict = LiveByCastIdField?.GetValue(null) as IDictionary;
        if (dict == null)
            return false;
        foreach (DictionaryEntry entry in dict)
        {
            var id = (SkillCastId)entry.Key;
            if (id.CasterObjectId != casterId || id.Generation != generation)
                continue;
            Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
                "SkillCastVisualHandle", BindingFlags.NonPublic);
            root = handleType?.GetField("VisualRoot")?.GetValue(entry.Value) as GameObject;
            return true;
        }
        return false;
    }

    static void ClearLiveVisualHandles() =>
        (LiveByCastIdField?.GetValue(null) as IDictionary)?.Clear();

    static IEnumerator WaitForRun(System.Threading.Tasks.Task run, float seconds = 8f)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(run.IsCompleted, "skill run must finish");
    }

    /// <summary>Fails on dev (phase gate + synchronous empty run teardown). PR1 holds through hit time.</summary>
    [UnityTest]
    public IEnumerator Npc_4038_visual_alive_mid_cast_gone_after_run_ends()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        Assert.NotNull(controllerAsset);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        MagicSkillUseDto use = Use(ObjectId, MobWindShackle, HitMs);

        EnterMonsterCast(monster, use);

        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "cast session must be live");
        Assert.Greater(LiveVisualCount(), 0, "visual director must keep a handle mid-cast");
        TryGetLiveVisualRoot(1, ObjectId, out GameObject midRoot);
        Assert.IsNotNull(midRoot, "composite root must exist before the presentation hold ends");

        float deadline = Time.realtimeSinceStartup + 8f;
        while (_pipeline.HasLiveCast(ObjectId) && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId), "session closes after run end");
        Assert.AreEqual(0, LiveVisualCount(), "visual handle removed after EndCast");
        if (midRoot != null)
            Assert.IsFalse(midRoot.activeSelf, "visual root torn down after cast");
    }

    [Test]
    public void Npc_4038_atk01_plays_while_cast_channel_is_held()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, RecordingCreatureController rec) =
            SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        MagicSkillUseDto use = Use(ObjectId, MobWindShackle, HitMs);
        EnterMonsterCast(monster, use);

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.Contains(MonsterAnim.Atk01, rec.CrossFadedStates);
    }

    [Test]
    public void Cancel_death_despawn_release_visual_hold_and_lease()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, HitMs));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));

        _pipeline.CancelCast(ObjectId, "magic-skill-canceled-packet");
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
        Assert.AreEqual(0, LiveVisualCount());
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
    }

    [UnityTest]
    public IEnumerator Two_npc_casts_second_visual_survives_first_end()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity a, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        (MonsterEntity b, _) = SpawnMonster(ObjectIdB, CursedSeerNpcId, controllerAsset);

        EnterMonsterCast(a, Use(ObjectId, MobWindShackle, HitMs));
        TryGetLiveVisualRoot(1, ObjectId, out GameObject rootA);
        Assert.IsNotNull(rootA);

        EnterMonsterCast(b, Use(ObjectIdB, MobWindShackle, HitMs));
        TryGetLiveVisualRoot(1, ObjectIdB, out GameObject rootB);
        Assert.IsNotNull(rootB);
        Assert.AreNotSame(rootA, rootB);

        _pipeline.CancelCast(ObjectId, "test-end-first");
        Assert.IsFalse(rootA.activeSelf);
        Assert.IsTrue(rootB.activeSelf, "first cast end must not tear down the second cast visuals");

        yield return null;
        _pipeline.CancelCast(ObjectIdB, "cleanup");
    }

    [Test]
    public void Server_impact_delivered_once_on_tick_even_when_rows_arrive_off_wall()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        int hitMs = 300;
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, hitMs));

        int started = Environment.TickCount;
        _pipeline.OnSkillHitRows(monster, MobWindShackle, 1, new[] { new Hit(TargetId, 5, 0) });
        Assert.AreEqual(0, _delivered.Count, "early rows must not deliver before impact wall");

        _pipeline.TickTimeouts(started + hitMs - 50);
        Assert.AreEqual(0, _delivered.Count, "wall not reached yet");

        _pipeline.TickTimeouts(started + hitMs + 10);
        Assert.AreEqual(1, _delivered.Count, "tick at wall delivers exactly once");
        CollectionAssert.AreEqual(new[] { MobWindShackle }, _delivered);
    }

    [Test]
    public void Missing_effect_prefab_still_delivers_on_server_impact_tick()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        int emptyClass = 4548;
        int hitMs = 200;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            EnterMonsterCast(monster, Use(ObjectId, emptyClass, hitMs));
            _pipeline.OnSkillHitRows(monster, emptyClass, 1, new[] { new Hit(TargetId, 1, 0) });
            _pipeline.TickTimeouts(Environment.TickCount + hitMs + 20);
            Assert.AreEqual(1, _delivered.Count);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    [Test]
    public void Missing_mob_body_sequence_logs_once_and_still_spawns_visual()
    {
        const int npcId = 16013;
        const int skillId = 5197;
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, npcId, controllerAsset);
        Assert.IsTrue(MobSkillAnimgrpTable.Instance.TryGetSequence(npcId, skillId, out string seq));
        Assert.AreEqual("spatk02", seq);

        LogAssert.Expect(LogType.Error, new Regex(
            "creature MobSkillAnimgrp body sequence unavailable npcId=" + npcId +
            " skillId=" + skillId + " seqName=\\[spatk02\\]"));
        EnterMonsterCast(monster, Use(ObjectId, skillId, HitMs));
        Assert.Greater(LiveVisualCount(), 0, "cast visuals still run when body seq is missing");
    }

    [UnityTest]
    public IEnumerator Mob_zero_hit_time_shows_visual_then_closes_session()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, 0));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));
        TryGetLiveVisualRoot(1, ObjectId, out GameObject root);
        Assert.IsNotNull(root, "hitTime 0 still shows presentation minimum");

        float deadline = Time.realtimeSinceStartup + 8f;
        while (_pipeline.HasLiveCast(ObjectId) && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId), "presentation minimum must close session");
    }

    [Test]
    public void Player_none_animation_cast_spawns_visual_exactly_once()
    {
        using var timing = new SkillPlanRealTiming(ObjectId, "MMagic");
        ServicePacketServices.Bind(animations: timing.Manager, effects: _effects);
        _entities.RegisterPlayer(ObjectId, timing.Caster);
        ControllerPacketServices.Bind(gameWorld: _world, animations: timing.Manager);

        MagicSkillUseDto use = Use(ObjectId, PlayerNoneAnimCast, HitMs, ObjectId);
        SkillExecutionPlan plan = ExecutePlayerBodyLess(use, timing.Caster, out System.Threading.Tasks.Task run);
        Assert.IsNotNull(plan);
        Assert.AreEqual(1, LiveVisualCount(), "production director is the only VFX entry for buff casts");
        Assert.IsFalse(run.IsCompleted);
        Assert.IsTrue(run.Wait(8000));

        ServicePacketServices.Bind(animations: _animations, effects: _effects);
        ControllerPacketServices.Bind(gameWorld: _world, animations: _animations);
    }

    [UnityTest]
    public IEnumerator Mob_self_buff_4160_releases_hold_after_presentation()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, 4160, HitMs, ObjectId));
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));
        float deadline = Time.realtimeSinceStartup + 8f;
        while (_pipeline.HasLiveCast(ObjectId) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
    }

    [Test]
    public void Empty_plan_run_is_not_synchronous_immediately_after_ExecuteCast()
    {
        using var timing = new SkillPlanRealTiming(ObjectId, "MMagic");
        ServicePacketServices.Bind(animations: timing.Manager, effects: _effects);
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(PlayerNoneAnimCast, 1);
        MagicSkillUseDto use = Use(ObjectId, PlayerNoneAnimCast, HitMs);
        use.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1)));
        SkillExecutionPlan plan = _executor.ExecuteCast(
            use, timing.Caster, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null,
            out System.Threading.Tasks.Task run);
        Assert.IsNotNull(plan);
        Assert.IsFalse(run.IsCompleted,
            "would be RED on dev with only phase-count gates removed: synchronous Completed tears down VFX");
        ServicePacketServices.Bind(animations: _animations, effects: _effects);
    }
}