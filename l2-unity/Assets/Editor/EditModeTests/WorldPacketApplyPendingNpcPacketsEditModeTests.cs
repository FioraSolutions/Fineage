using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

public sealed class WorldPacketApplyPendingNpcPacketsEditModeTests
{
    const int ObjectId = 92001;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    sealed class NoopVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class RecordingMoves : IMoveAllCharacters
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
}