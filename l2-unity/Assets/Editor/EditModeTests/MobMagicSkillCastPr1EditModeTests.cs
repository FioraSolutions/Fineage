using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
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
    ProjectileManager _projectileManager;
    IProjectileManager _prevProjectiles;
    object _prevProjectileSingleton;
    CombatFacingService _facing;
    CombatFacingService _prevFacing;
    GameObject _facingGo;
    int _mainThreadId;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly FieldInfo ProjectileSingletonField = typeof(ProjectileManager).GetField(
        "_instance", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly FieldInfo NetworkAnimReceiveField = typeof(Entity).GetField(
        "_networkAnimationReceive", BindingFlags.Instance | BindingFlags.NonPublic);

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
        _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        _delivered.Clear();
        _ends.Clear();
        EntityActionSkill.EditModeClearBodySequenceLogDedupe();
        ClearLiveVisualHandles();

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("mob-cast-pr1-world");
        _spawned.Add(_worldGo);
        _world = _worldGo.AddComponent<World>();
        InjectWorldEntities(_world, _entities);
        _prevFacing = CombatPacketServices.Facing;
        _facingGo = new GameObject("mob-cast-pr1-facing");
        _spawned.Add(_facingGo);
        _facing = _facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(_facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: _facing);

        _animations = new AnimationManager();
        _prevCtrlAnim = ControllerPacketServices.Animations;
        _prevAnimPacket = AnimationPacketServices.Animations;
        _prevServiceAnim = ServicePacketServices.Animations;
        _effects = CreateEffectManager();
        _prevEffects = ServicePacketServices.Effects;

        ControllerPacketServices.Bind(gameWorld: _world, animations: _animations, effects: _effects);
        AnimationPacketServices.Bind(animations: _animations);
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

        _prevProjectiles = ProjectilePacketServices.Projectiles;
        _prevProjectileSingleton = ProjectileSingletonField?.GetValue(null);
        ProjectileSingletonField?.SetValue(null, null);
        var pmGo = new GameObject("mob-cast-pr1-projectiles");
        _spawned.Add(pmGo);
        _projectileManager = pmGo.AddComponent<ProjectileManager>();
        _projectileManager.defaultSettings = new ProjectileData
        {
            speedCurve = ProjectileData.CreateDefaultSpeedCurve(),
        };
        ProjectilePacketServices.Bind(projectiles: _projectileManager);

        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        ProjectilePacketServices.Bind(projectiles: _prevProjectiles);
        ProjectileSingletonField?.SetValue(null, _prevProjectileSingleton);
        SkillExecutorPacketServices.Bind(_prevExecutor);
        SkillCastPipelinePacketServices.Bind(_prevPipeline);
        ServicePacketServices.Bind(animations: _prevServiceAnim, effects: _prevEffects);
        AnimationPacketServices.Bind(animations: _prevAnimPacket);
        CombatPacketServices.Bind(facing: _prevFacing);
        ControllerPacketServices.Bind(animations: _prevCtrlAnim, gameWorld: null, effects: null);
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

    static void WireNetworkAnimationReceive(Entity entity, NetworkAnimationController nac)
    {
        Assert.IsNotNull(NetworkAnimReceiveField, "_networkAnimationReceive");
        NetworkAnimReceiveField.SetValue(entity, nac);
    }

    (MonsterEntity Monster, NetworkAnimationController Controller) SpawnMonsterWithNetworkAnim(
        int objectId, int npcId, RuntimeAnimatorController controllerAsset)
    {
        var root = new GameObject("monster-nac-" + objectId);
        _spawned.Add(root);
        root.SetActive(true);
        var monster = root.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId, NpcId = npcId };
        monster.Status = new Status();
        monster.Status.SetHp(100);
        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controllerAsset;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var nac = root.AddComponent<NetworkAnimationController>();
        PooledNpcAnimatorLifecycle.ResetAnimators(root);
        nac.Initialize();
        AnimPlayback.RestoreAnimatorSpeed(nac);
        WireNetworkAnimationReceive(monster, nac);
        _animations.RegisterController(objectId, nac, monster);
        _entities.RegisterNpc(objectId, monster);
        return (monster, nac);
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

    /// <summary>Production path: unbound <see cref="MagicSkillUseDto"/>; hold opens in <see cref="SkillCastResourceRegistry.Acquire"/> via <see cref="EntityActionSkill.Enter"/> → ExecuteCast.</summary>
    void EnterMonsterCast(MonsterEntity monster, MagicSkillUseDto use)
    {
        // Cast hold is bound once in SkillCastSession.Start (SkillCastResources.Acquire via OnCastPlanned).
        var entry = new EntityActionSkill(new L2PawnYaw());
        entry.Enter(monster, use);
    }

    SkillExecutionPlan ExecutePlayerBodyLess(MagicSkillUseDto use, PlayerEntity caster, out System.Threading.Tasks.Task run)
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(use.SkillId, use.SkillLvl);
        return _executor.ExecuteCast(
            use, caster, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null,
            out run);
    }

    static int LiveVisualCount()
    {
        var dict = LiveByCastIdField?.GetValue(null) as System.Collections.IDictionary;
        return dict?.Count ?? 0;
    }

    static bool TryGetLiveVisualRoot(ulong generation, int casterId, out GameObject root)
    {
        root = null;
        var dict = LiveByCastIdField?.GetValue(null) as System.Collections.IDictionary;
        if (dict == null)
            return false;
        foreach (System.Collections.DictionaryEntry entry in dict)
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
        (LiveByCastIdField?.GetValue(null) as System.Collections.IDictionary)?.Clear();

    static IEnumerator WaitForRun(System.Threading.Tasks.Task run, float seconds = 8f)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(run.IsCompleted, "skill run must finish");
    }

    static IEnumerator WaitRealtimeSeconds(float seconds)
    {
        float deadline = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < deadline)
            yield return null;
    }

    static int CountSkillVisualCompositeRoots()
    {
        int count = 0;
        foreach (CompositeEffectV2 composite in Resources.FindObjectsOfTypeAll<CompositeEffectV2>())
        {
            if (composite == null || !composite.gameObject.scene.IsValid())
                continue;
            if (composite.gameObject.name.StartsWith("skill-visual-", StringComparison.Ordinal))
                count++;
        }
        return count;
    }

    static CompositeEffectV2 FindCompositeOnVisualRoot(GameObject visualRoot) =>
        visualRoot != null ? visualRoot.GetComponentInChildren<CompositeEffectV2>(true) : null;

    static int CountCompositePartChildren(GameObject visualRoot)
    {
        CompositeEffectV2 composite = FindCompositeOnVisualRoot(visualRoot);
        return composite != null ? composite.transform.childCount : 0;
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

        yield return WaitRealtimeSeconds(HitMs * 0.5f / 1000f);

        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "cast session must still be live near half hit time");
        Assert.Greater(LiveVisualCount(), 0, "visual director must keep a handle mid-cast");
        TryGetLiveVisualRoot(1, ObjectId, out GameObject midRoot);
        Assert.IsNotNull(midRoot, "composite root must exist before the presentation hold ends");
        Assert.IsTrue(midRoot.activeSelf, "visual root must stay active mid-cast");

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
        (MonsterEntity monster, NetworkAnimationController nac) =
            SpawnMonsterWithNetworkAnim(ObjectId, CursedSeerNpcId, controllerAsset);
        MagicSkillUseDto use = Use(ObjectId, MobWindShackle, HitMs);
        EnterMonsterCast(monster, use);

        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Animator animator = nac.GetAnimator();
        Assert.NotNull(animator);
        animator.Update(0.1f);
        Assert.IsTrue(PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, MonsterAnim.Atk01),
            "MobSkillAnimgrp atk01 body must play under cast hold");
    }

    [Test]
    public void Cancel_release_visual_hold_and_lease()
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

    [Test]
    public void Death_during_cast_releases_visual_hold_and_lease()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, HitMs));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));

        _pipeline.OnCastRunEnded(ObjectId, 1UL, MobWindShackle, SkillRunEnd.Dead);
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
        Assert.AreEqual(0, LiveVisualCount());
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
    }

    [Test]
    public void Despawn_during_cast_releases_visual_hold_and_lease()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, HitMs));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));

        _pipeline.CancelCast(ObjectId, SkillCastEndReason.Despawned, "npc-despawn");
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
        Assert.IsTrue(rootA == null, "teardown destroys the first cast visual root");
        Assert.IsTrue(rootB.activeSelf, "first cast end must not tear down the second cast visuals");

        yield return null;
        _pipeline.CancelCast(ObjectIdB, "cleanup");
    }

    [UnityTest]
    public IEnumerator Same_mob_two_casts_second_visual_survives_first_end()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);

        const int shortHit = 120;
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, shortHit));
        TryGetLiveVisualRoot(1, ObjectId, out GameObject rootGen1);
        Assert.IsNotNull(rootGen1);

        yield return WaitRealtimeSeconds(0.05f);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, shortHit));
        TryGetLiveVisualRoot(2, ObjectId, out GameObject rootGen2);
        Assert.IsNotNull(rootGen2);
        Assert.AreNotSame(rootGen1, rootGen2);

        yield return WaitRealtimeSeconds(shortHit / 1000f + 0.05f);
        Assert.IsNotNull(rootGen2, "second cast visual must survive the first run ending");
        Assert.IsTrue(rootGen2.activeSelf, "second effect still alive when the first presentation hold ends");

        float deadline = Time.realtimeSinceStartup + 8f;
        while (_pipeline.HasLiveCast(ObjectId) && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsTrue(rootGen2 == null || !rootGen2.activeSelf, "latest cast visual eventually tears down");
    }

    [Test]
    public void Server_impact_delivered_once_on_tick_for_early_on_time_and_late_rows()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        int hitMs = 800;
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, hitMs));

        int started = Environment.TickCount;
        _pipeline.OnSkillHitRows(monster, MobWindShackle, 1, new[] { new Hit(TargetId, 5, 0) });
        Assert.AreEqual(0, _delivered.Count, "early rows must not deliver before impact wall");

        _pipeline.TickTimeouts(started + hitMs - 200);
        Assert.AreEqual(0, _delivered.Count, "wall not reached yet");

        _pipeline.TickTimeouts(started + hitMs);
        Assert.AreEqual(1, _delivered.Count, "tick exactly at wall delivers once");
        CollectionAssert.AreEqual(new[] { MobWindShackle }, _delivered);

        _delivered.Clear();
        (MonsterEntity monsterLate, _) = SpawnMonster(ObjectIdB, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monsterLate, Use(ObjectIdB, MobWindShackle, hitMs));
        int startedLate = Environment.TickCount;
        _pipeline.TickTimeouts(startedLate + hitMs + 40);
        Assert.AreEqual(0, _delivered.Count, "no rows yet: wall alone must not deliver");

        _pipeline.OnSkillHitRows(monsterLate, MobWindShackle, 1, new[] { new Hit(TargetId, 5, 0) });
        Assert.AreEqual(1, _delivered.Count, "late rows after wall still deliver on arrival tick");
    }

    [Test]
    public void Missing_effect_prefab_still_delivers_on_server_impact_tick()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        int emptyClass = 4548;
        int hitMs = 200;
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillVisual\\] skillId=4548 level=1 visualKey=.*missing:.*EffectClass"));
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillVisualDirector\\] skillId=4548 level=1 prefab=phase:casting missing field=EffectClass"));
        EnterMonsterCast(monster, Use(ObjectId, emptyClass, hitMs));
        _pipeline.OnSkillHitRows(monster, emptyClass, 1, new[] { new Hit(TargetId, 1, 0) });
        _pipeline.TickTimeouts(Environment.TickCount + hitMs + 20);
        Assert.AreEqual(1, _delivered.Count);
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

        EnterMonsterCast(monster, Use(ObjectId, skillId, HitMs));
        Assert.Greater(LiveVisualCount(), 0, "repeat cast still runs visuals; missing-seq log is deduped");
    }

    [UnityTest]
    public IEnumerator Mob_zero_hit_time_releases_channel_immediately_keeps_visual_until_minimum()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, 0));
        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId),
            "hitTime 0 must not block the cast channel for the default presentation window");
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));
        TryGetLiveVisualRoot(1, ObjectId, out GameObject root);
        Assert.IsNotNull(root, "hitTime 0 still shows presentation minimum");

        float deadline = Time.realtimeSinceStartup + 8f;
        while (_pipeline.HasLiveCast(ObjectId) && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId), "presentation minimum must close session");
    }

    [UnityTest]
    public IEnumerator Player_none_animation_cast_spawns_one_visual_composite()
    {
        using var timing = new SkillPlanRealTiming(ObjectId, "MMagic");
        ServicePacketServices.Bind(animations: timing.Manager, effects: _effects);
        _entities.RegisterPlayer(ObjectId, timing.Caster);
        ControllerPacketServices.Bind(gameWorld: _world, animations: timing.Manager, effects: _effects);

        int before = CountSkillVisualCompositeRoots();
        MagicSkillUseDto use = Use(ObjectId, PlayerNoneAnimCast, HitMs, ObjectId);
        SkillExecutionPlan plan = ExecutePlayerBodyLess(use, timing.Caster, out System.Threading.Tasks.Task run);
        Assert.IsNotNull(plan);
        Assert.AreEqual(before + 1, CountSkillVisualCompositeRoots(),
            "production director spawns exactly one composite visual root");
        Assert.IsFalse(run.IsCompleted);
        yield return WaitForRun(run);

        ServicePacketServices.Bind(animations: _animations, effects: _effects);
        ControllerPacketServices.Bind(gameWorld: _world, animations: _animations, effects: _effects);
    }

    [UnityTest]
    public IEnumerator Body_less_presentation_run_finishes_on_unity_main_thread()
    {
        using var timing = new SkillPlanRealTiming(ObjectId, "MMagic");
        ServicePacketServices.Bind(animations: timing.Manager, effects: _effects);
        _entities.RegisterPlayer(ObjectId, timing.Caster);
        ControllerPacketServices.Bind(gameWorld: _world, animations: timing.Manager, effects: _effects);

        MagicSkillUseDto use = Use(ObjectId, PlayerNoneAnimCast, 80, ObjectId);
        ExecutePlayerBodyLess(use, timing.Caster, out System.Threading.Tasks.Task run);
        yield return WaitForRun(run);
        Assert.AreEqual(_mainThreadId, SkillAnimationRunner.EditModeLastFinishRunThreadId,
            "FinishRun / pipeline teardown must run on Unity's main thread");

        ServicePacketServices.Bind(animations: _animations, effects: _effects);
        ControllerPacketServices.Bind(gameWorld: _world, animations: _animations, effects: _effects);
    }

    [UnityTest]
    public IEnumerator Mob_self_buff_4160_releases_hold_after_presentation()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        EnterMonsterCast(monster, Use(ObjectId, 4160, HitMs, ObjectId));
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));
        Assert.Greater(LiveVisualCount(), 0, "self-buff visual must be visible during the cast hold");
        TryGetLiveVisualRoot(1, ObjectId, out GameObject buffRoot);
        Assert.IsNotNull(buffRoot);
        Assert.IsTrue(buffRoot.activeSelf);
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
        SkillExecutionPlan plan = _executor.ExecuteCast(
            use, timing.Caster, SkillPlanKind.Magic,
            SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null,
            out System.Threading.Tasks.Task run);
        Assert.IsNotNull(plan);
        Assert.IsFalse(run.IsCompleted,
            "would be RED on dev with only phase-count gates removed: synchronous Completed tears down VFX");
        ServicePacketServices.Bind(animations: _animations, effects: _effects);
    }

    [UnityTest]
    public IEnumerator Npc_after_cast_can_walk_attack_and_die_with_restored_attack_speed()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        Assert.NotNull(controllerAsset);
        (MonsterEntity monster, NetworkAnimationController nac) =
            SpawnMonsterWithNetworkAnim(ObjectId, CursedSeerNpcId, controllerAsset);
        Animator animator = nac.GetAnimator();
        Assert.NotNull(animator);

        int shortHit = 80;
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, shortHit));
        yield return WaitRealtimeSeconds(shortHit / 1000f + 0.2f);

        Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId));
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
        Assert.AreEqual(1f, animator.speed, 1e-3f, "run exit must restore animator speed for locomotion/combat");
        Assert.AreEqual(1f, nac.GetFloat("patkspd"), 1e-3f, "run exit must restore patkspd");

        nac.CrossFadeInFixedTime(MonsterAnim.Walk, 0.05f);
        animator.Update(0.1f);
        Assert.IsTrue(PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, MonsterAnim.Walk),
            "mob must crossfade into walk after cast");

        nac.CrossFadeInFixedTime(MonsterAnim.Atk01, 0.05f);
        animator.Update(0.1f);
        Assert.IsTrue(PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, MonsterAnim.Atk01),
            "mob must attack after cast");

        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        Assert.IsTrue(animator.HasState(0, deathHash), "precondition: death state exists");
        monster.SetDead(true);
        monster.ActionSlot.DeathPoseHeld = true;
        animator.Play(deathHash, 0, 0f);
        animator.Update(0.1f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
            "mob must enter death after cast");
    }

    [UnityTest]
    public IEnumerator Npc_4038_projectile_and_hit_visible_when_rows_arrive_after_hit_time()
    {
        var controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        (MonsterEntity monster, _) = SpawnMonster(ObjectId, CursedSeerNpcId, controllerAsset);
        int hitMs = HitMs;
        EnterMonsterCast(monster, Use(ObjectId, MobWindShackle, hitMs));

        yield return WaitRealtimeSeconds(hitMs / 1000f + 0.05f);
        TryGetLiveVisualRoot(1, ObjectId, out GameObject visualRoot);
        Assert.IsNotNull(visualRoot, "deferred visual teardown keeps the root past hit time when rows are pending");
        Assert.IsTrue(visualRoot.activeSelf);
        int partsBeforeRows = CountCompositePartChildren(visualRoot);

        int deliveredBeforeRows = _delivered.Count;
        _pipeline.OnSkillHitRows(monster, MobWindShackle, 1, new[] { new Hit(TargetId, 5, 0) });
        Assert.AreEqual(deliveredBeforeRows, _delivered.Count, "late rows alone must not deliver");

        float deadline = Time.realtimeSinceStartup + 4f;
        int partsAtLaunch = partsBeforeRows;
        while (Time.realtimeSinceStartup < deadline)
        {
            int partsNow = CountCompositePartChildren(visualRoot);
            if (partsNow > partsAtLaunch)
                partsAtLaunch = partsNow;
            _pipeline.TickTimeouts(Environment.TickCount);
            if (_delivered.Count > deliveredBeforeRows)
                break;
            yield return null;
        }

        Assert.Greater(partsAtLaunch, partsBeforeRows,
            "projectile or hit parts must spawn after late rows via natural tick, not manual force");
        Assert.AreEqual(1, _delivered.Count - deliveredBeforeRows, "hit delivered exactly once at impact wall");
    }
}