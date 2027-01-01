using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Object = UnityEngine.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

public sealed class WorldPacketApplyPendingNpcPacketsEditModeTests
{
    const int ObjectId = 92001;
    const int WarCrySkillId = 4092;
    const int HitMs = 2000;
    const int CastMs = 2500;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    sealed class NoopVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class NoopAnimationRoster : IAnimationRoster
    {
        public void UnregisterController(EntityHandle expected) { }

        public void RetireUnanimated(int objectId) { }
    }

    sealed class NoopMoveRoster : IMoveRoster
    {
        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    sealed class NoopEntityActionRoster : IEntityActionRoster
    {
        public void Remove(IWorldEntity entity) { }
    }

    internal sealed class RecordingMoves : IMoveAllCharacters
    {
        public int AddCount;
        public int LastAddId;

        public void AddMoveData(int id, MovementData data)
        {
            AddCount++;
            LastAddId = id;
        }

        public void CancelMove(int objId) { }

        public MovementData GetMove(int objId) => null;

        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    GameObject _worldGo;
    GameObject _mgrGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    EntityActionMachine _actions;
    MonsterEntity _entity;
    RecordingMoves _recordingMoves;
    object _savedControllerMoves;
    IObjectResolver _savedGameContainer;
    AnimationManager _animations;
    IAnimationManager _savedAnimations;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _savedGameContainer = App.GameContainer;
        App.GameContainer = null;
        _savedControllerMoves = ControllerMovesField.GetValue(null);
        ControllerPacketServices.EditorClearMovesBinding();
        ClearMoveAllCharactersSingleton();

        _recordingMoves = new RecordingMoves();
        ControllerMovesField.SetValue(null, _recordingMoves);

        _savedAnimations = AnimationPacketServices.Animations;
        _animations = new AnimationManager();
        AnimationPacketServices.Bind(animations: _animations);

        _entities = new WorldEntityRegistry<Entity>();

        _mgrGo = new GameObject("gm");
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        _worldGo = new GameObject("world");
        _world = _worldGo.AddComponent<World>();
        MarkNpcSpawnPending(_world, ObjectId);

        _actions = new EntityActionMachine(null, null, null, null, null);
        ControllerMovesField.SetValue(null, _recordingMoves);
        ControllerPacketServices.Bind(gameWorld: _world);
        EntityActionPacketServices.Bind(actions: _actions);
        var monsterApply = new MonsterWorldApply(_actions);
        _apply = new WorldPacketApply(null, null, null, null, monsterApply, null, manager, null, null);
        InjectWorldField("_entities", _entities);
        InjectWorldField("_visibility", new NoopVisibilityRoster());
        InjectWorldField("_animationRoster", new NoopAnimationRoster());
        InjectWorldField("_moveRoster", new NoopMoveRoster());
        InjectWorldField("_entityActions", new NoopEntityActionRoster());
        InjectWorldField("_worldApply", _apply);
        WorldApplyPacketServices.Bind(gameWorld: _world, manager: manager, worldApply: _apply);

        var mobGo = new GameObject("mob");
        _entity = mobGo.AddComponent<MonsterEntity>();
        _entity.Identity = new EntityIdentity { Id = ObjectId, Name = "mob" };
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ControllerPacketServices.EditorClearMovesBinding();
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        DestroyGameLifetimeScope();
        ClearMoveAllCharactersSingleton();
        ControllerMovesField.SetValue(null, _savedControllerMoves);
        AnimationPacketServices.Bind(animations: _savedAnimations);
        _animations = null;
        App.GameContainer = _savedGameContainer;
        if (_entity != null)
            Object.DestroyImmediate(_entity.gameObject);
        if (_worldGo != null)
            Object.DestroyImmediate(_worldGo);
        if (_mgrGo != null)
            Object.DestroyImmediate(_mgrGo);
    }

    [Test]
    public void MoveTo_while_spawn_pending_is_replayed_on_CompleteAsyncNpcSpawn()
    {
        Vector3 dest = new Vector3(10f, 0f, 20f);
        Vector3 current = new Vector3(1f, 0f, 2f);
        CharMoveToLocationDto dto = CharMoveToLocationDto.FromUnity(ObjectId, dest, current);

        _apply.MoveTo(ObjectId, dest, current, dto);
        Assert.AreEqual(1, GetPendingPacketCount(ObjectId));

        RegisterEntity();
        _entity.transform.position = current;
        _entity.Identity.Position = current;
        ClearNpcSpawnPending(_world, ObjectId);
        _apply.NoteExpectedSpawn(ObjectId);
        _world.RegisterNpc(_entity);
        _apply.CompleteAsyncNpcSpawn(ObjectId);

        Assert.AreEqual(0, GetPendingPacketCount(ObjectId));
        Assert.AreEqual(EntityActionKind.Move, _entity.ActionSlot.Action);
        Assert.AreEqual(1, _recordingMoves.AddCount);
        Assert.AreEqual(ObjectId, _recordingMoves.LastAddId);
    }

    [Test]
    public void Die_while_spawn_pending_is_replayed_on_CompleteAsyncNpcSpawn()
    {
        DieDto dto = DieDto.FromZoneWire(ObjectId);

        _apply.Die(dto);
        Assert.AreEqual(1, GetPendingPacketCount(ObjectId));

        RegisterEntity();
        ClearNpcSpawnPending(_world, ObjectId);
        _apply.NoteExpectedSpawn(ObjectId);
        _world.RegisterNpc(_entity);
        _apply.CompleteAsyncNpcSpawn(ObjectId);

        Assert.AreEqual(0, GetPendingPacketCount(ObjectId));
        Assert.IsTrue(_entity.GetDead());
    }

    [Test]
    public void CancelNpcSpawnRetry_clears_held_packets_without_replay()
    {
        CharMoveToLocationDto dto = CharMoveToLocationDto.FromUnity(ObjectId, new Vector3(5f, 0f, 5f), Vector3.zero);
        _apply.MoveTo(ObjectId, dto.NewPosition, dto.OldPosition, dto);
        Assert.AreEqual(1, GetPendingPacketCount(ObjectId));

        _apply.CancelNpcSpawnRetry(ObjectId);
        Assert.AreEqual(0, GetPendingPacketCount(ObjectId));

        ClearNpcSpawnPending(_world, ObjectId);
        _apply.NoteExpectedSpawn(ObjectId);
        _world.RegisterNpc(_entity);
        _apply.CompleteAsyncNpcSpawn(ObjectId);

        Assert.AreEqual(EntityActionKind.Idle, _entity.ActionSlot.Action);
        Assert.IsFalse(_entity.GetDead());
        Assert.AreEqual(0, _recordingMoves.AddCount);
    }

    [Test]
    public void MagicSkillUse_while_spawn_pending_replays_with_remaining_hit_time()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        MagicSkillUseDto use = MakeUse(HitMs, CastMs);
        _apply.MagicSkillUse(use);
        Assert.AreEqual(1, GetPendingCastEventCount(ObjectId));
        SetCastEventArrival(ObjectId, 0, Time.realtimeSinceStartupAsDouble - 0.5d);

        RegisterMob();

        Assert.AreEqual(EntityActionKind.Skill, _entity.ActionSlot.Action);
        var payload = _entity.ActionSlot.Payload as MagicSkillUseDto;
        Assert.IsNotNull(payload);
        Assert.GreaterOrEqual(payload.HitTime, 1400);
        Assert.LessOrEqual(payload.HitTime, 1600);
    }

    [Test]
    public void MagicSkillUse_after_cast_window_expires_does_not_play_skill()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse(HitMs, CastMs));
        SetCastEventArrival(ObjectId, 0, Time.realtimeSinceStartupAsDouble - 3d);

        RegisterMob();

        Assert.AreEqual(EntityActionKind.Idle, _entity.ActionSlot.Action);
    }

    [Test]
    public void MagicSkillUse_only_latest_still_running_cast_is_replayed()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse(HitMs, CastMs, skillId: 1177));
        _apply.MagicSkillUse(MakeUse(HitMs, CastMs, skillId: 3));
        _apply.MagicSkillUse(MakeUse(HitMs, CastMs));

        double now = Time.realtimeSinceStartupAsDouble;
        SetCastEventArrival(ObjectId, 0, now - 5d);
        SetCastEventArrival(ObjectId, 1, now - 4d);
        SetCastEventArrival(ObjectId, 2, now - 0.5d);

        RegisterMob();

        Assert.AreEqual(EntityActionKind.Skill, _entity.ActionSlot.Action);
        var payload = _entity.ActionSlot.Payload as MagicSkillUseDto;
        Assert.IsNotNull(payload);
        Assert.AreEqual(WarCrySkillId, payload.SkillId);
    }

    [Test]
    public void MagicSkillUse_then_Canceled_before_register_plays_nothing()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse());
        _apply.MagicSkillCanceled(MagicSkillCanceledDto.FromNet(ObjectId));
        Assert.AreEqual(2, GetPendingCastEventCount(ObjectId));

        RegisterMob();

        Assert.AreEqual(EntityActionKind.Idle, _entity.ActionSlot.Action);
    }

    [Test]
    public void MagicSkillUse_then_Die_before_register_leaves_mob_dead_without_cast()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse());
        _apply.Die(DieDto.FromZoneWire(ObjectId));

        RegisterMob();

        Assert.IsTrue(_entity.GetDead());
        Assert.AreEqual(EntityActionKind.Idle, _entity.ActionSlot.Action);
    }

    [Test]
    public void CancelNpcSpawnRetry_clears_deferred_cast_before_same_id_respawns()
    {
        _apply.NoteExpectedSpawn(ObjectId);
        _apply.MagicSkillUse(MakeUse());
        Assert.AreEqual(1, GetPendingCastEventCount(ObjectId));

        _apply.CancelNpcSpawnRetry(ObjectId);
        Assert.AreEqual(0, GetPendingCastEventCount(ObjectId));

        RegisterMob();
        Assert.AreEqual(EntityActionKind.Idle, _entity.ActionSlot.Action);
    }

    [Test]
    public void MagicSkillUse_unknown_caster_logs_throttled_warning_and_does_not_queue()
    {
        ClearNpcSpawnPending(_world, ObjectId);
        LogAssert.Expect(
            LogType.Warning,
            new System.Text.RegularExpressions.Regex(
                "\\[MagicSkillUse\\] caster not in world objectId=" + ObjectId + " skillId=" + WarCrySkillId));

        _apply.MagicSkillUse(MakeUse());
        Assert.AreEqual(0, GetPendingCastEventCount(ObjectId));
    }

    [Test]
    public void MagicSkillLaunched_with_missing_target_does_not_error()
    {
        RegisterMob();
        GameObject hitsGo = new GameObject("hitmgr");
        HitManager hitManager = hitsGo.AddComponent<HitManager>();
        HitPacketServices.Bind(hits: hitManager);
        GamePacketServices.Bind(gameWorld: _world);
        try
        {
            var launched = new MagicSkillLaunchedDto();
            launched.InitFromNet(
                ObjectId,
                WarCrySkillId,
                1,
                new[] { 88002 },
                new[] { new Hit(88002, 12, 0) });

            LogAssert.NoUnexpectedReceived();
            _apply.MagicSkillLaunched(launched);
        }
        finally
        {
            HitPacketServices.Bind(hits: null);
            GamePacketServices.Bind(gameWorld: null);
            Object.DestroyImmediate(hitsGo);
        }
    }

    MagicSkillUseDto MakeUse(int hitMs = HitMs, int castMs = CastMs, int skillId = WarCrySkillId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(ObjectId, 0, skillId, 1, hitMs, castMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    void RegisterMob()
    {
        RegisterEntity();
        if (!_animations.TryGetEntityHandle(ObjectId, out _))
        {
            _animations.RegisterController(
                ObjectId,
                new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MMagic"),
                _entity);
        }

        ClearNpcSpawnPending(_world, ObjectId);
        if (!_apply.IsExpectedSpawn(ObjectId))
            _apply.NoteExpectedSpawn(ObjectId);
        _world.RegisterNpc(_entity);
        _apply.CompleteAsyncNpcSpawn(ObjectId);
    }

    void RegisterEntity()
    {
        if (_entity.Status == null)
            _entity.Status = new Status();
        if (_entity.Stats == null)
            _entity.Stats = new Stats();
        _entity.SetDead(false);
        _entity.Status.SetHp(100);
    }

    void InjectWorldField(string name, object value)
    {
        FieldInfo field = typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(_world, value);
    }

    static void ClearMoveAllCharactersSingleton()
    {
        FieldInfo field = typeof(MoveAllCharacters).GetField(
            "_instance",
            BindingFlags.Static | BindingFlags.NonPublic);
        field?.SetValue(null, null);
    }

    static void MarkNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Add(objectId);
    }

    static void ClearNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Remove(objectId);
    }

    public static void ExpectWorldMetaTableBootstrapLogs()
    {
        LogAssert.Expect(
            LogType.Error,
            "[World] MetaTable NpcgrpTable: using non-DI empty instance; check GameLifetimeScope table registration");
        LogAssert.Expect(
            LogType.Error,
            "[World] MetaTable NpcNameTable: using non-DI empty instance; check GameLifetimeScope table registration");
    }

    public static void DestroyGameLifetimeScope()
    {
        var scope = Object.FindFirstObjectByType<GameLifetimeScope>(FindObjectsInactive.Include);
        if (scope != null)
            Object.DestroyImmediate(scope.gameObject);
    }

    int GetPendingPacketCount(int objectId)
    {
        FieldInfo field = typeof(WorldPacketApply).GetField(
            "_pendingNpcPackets",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var dict = (Dictionary<int, List<System.Action>>)field.GetValue(_apply);
        return dict.TryGetValue(objectId, out List<System.Action> list) ? list.Count : 0;
    }

    int GetPendingCastEventCount(int objectId)
    {
        IDictionary tracks = GetPendingCastTracks();
        if (!tracks.Contains(objectId))
            return 0;
        object track = tracks[objectId];
        FieldInfo eventsField = track.GetType().GetField("Events", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var events = (IList)eventsField.GetValue(track);
        return events.Count;
    }

    void SetCastEventArrival(int objectId, int eventIndex, double arrivalRealtime)
    {
        IList events = GetCastEvents(objectId);
        Assert.IsTrue(eventIndex >= 0 && eventIndex < events.Count);
        object entry = events[eventIndex];
        FieldInfo arrivalField = entry.GetType().GetField("ArrivalRealtime", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        arrivalField.SetValue(entry, arrivalRealtime);
    }

    IList GetCastEvents(int objectId)
    {
        IDictionary tracks = GetPendingCastTracks();
        object track = tracks[objectId];
        FieldInfo eventsField = track.GetType().GetField("Events", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return (IList)eventsField.GetValue(track);
    }

    IDictionary GetPendingCastTracks()
    {
        FieldInfo field = typeof(WorldPacketApply).GetField(
            "_pendingCastTracks",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return (IDictionary)field.GetValue(_apply);
    }
}