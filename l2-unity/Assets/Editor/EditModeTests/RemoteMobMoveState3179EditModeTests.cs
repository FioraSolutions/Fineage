using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3179: remote mob MoveState/locomotion, Y-only wire snap, no horizontal teleport on aggro chase.</summary>
public sealed class RemoteMobMoveState3179EditModeTests
{
    const int ObjectIdElpy = 317_901;
    const int ObjectIdGuard = 317_902;
    const int ObjectIdMob = 317_903;
    const uint WireGen = 4;
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    GameObject _worldGo;
    GameObject _mgrGo;
    GameObject _sessionGo;
    GameObject _facingGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    EntityActionMachine _actions;
    NetSession _session;
    WorldDomainSink _sink;
    RecordingMoves _moves;
    object _savedControllerMoves;
    CombatFacingService _savedFacing;
    readonly List<GameObject> _created = new List<GameObject>();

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

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        _savedControllerMoves = ControllerMovesField.GetValue(null);
        ControllerPacketServices.EditorClearMovesBinding();
        _moves = new RecordingMoves();
        ControllerMovesField.SetValue(null, _moves);

        _entities = new WorldEntityRegistry<Entity>();
        _savedFacing = CombatPacketServices.Facing;
        _facingGo = Track(new GameObject("facing-3179"));
        CombatFacingService facing = _facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", Inst)?.SetValue(facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: facing);

        _mgrGo = Track(new GameObject("gm-3179"));
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        _worldGo = Track(new GameObject("world-3179"));
        _world = _worldGo.AddComponent<World>();
        InjectWorld("_entities", _entities);
        InjectWorld("_visibility", new NoopVisibilityRoster());

        _actions = new EntityActionMachine(null, new L2PawnYaw(), null, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        var monsterApply = new MonsterWorldApply(_actions);
        var npcApply = new NpcWorldApply(null, _actions);
        _apply = new WorldPacketApply(null, null, null, npcApply, monsterApply, null, manager, null, null);
        InjectWorld("_worldApply", _apply);

        _sink = new WorldDomainSink(_apply, _world, null);
        _sessionGo = Track(new GameObject("net-3179"));
        _session = _sessionGo.AddComponent<NetSession>();
        _session.BindDomainSink(_sink);

        WorldApplyPacketServices.Bind(gameWorld: _world, manager: manager, worldApply: _apply);
        ControllerPacketServices.Bind(gameWorld: _world);
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        CombatPacketServices.Bind(facing: _savedFacing);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ControllerPacketServices.EditorClearMovesBinding();
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        ControllerMovesField.SetValue(null, _savedControllerMoves);
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
        ZoneWireEntityRegistry.Clear();
        if (_sessionGo != null)
            Object.DestroyImmediate(_sessionGo);
        if (_worldGo != null)
            Object.DestroyImmediate(_worldGo);
        if (_mgrGo != null)
            Object.DestroyImmediate(_mgrGo);
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _created.Add(go);
        return go;
    }

    void InjectWorld(string fieldName, object value) =>
        typeof(World).GetField(fieldName, Inst).SetValue(_world, value);

    static Vector3 L2Unity(int x, int y, int z) =>
        VectorUtils.ConvertPosToUnity(new Vector3(x, y, z));

    static void NoteWire(int objectId)
    {
        ZoneWireEntityRegistry.NoteWirePresence(objectId, WireGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
    }

    void ApplyMoveState(int objectId, Vector3 origin, Vector3 dest, bool running = true)
    {
        Vector3 o = VectorUtils.ConvertPosUnityToL2j(origin);
        Vector3 d = VectorUtils.ConvertPosUnityToL2j(dest);
        var msg = new MoveStateMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = WireGen,
            OriginX = (int)o.x,
            OriginY = (int)o.y,
            OriginZ = (int)o.z,
            DestX = (int)d.x,
            DestY = (int)d.y,
            DestZ = (int)d.z,
            Running = running,
        };
        typeof(NetSession).GetMethod("ApplyMoveState", Inst).Invoke(_session, new object[] { msg });
    }

    MonsterEntity RegisterElpy(Vector3 at)
    {
        var go = Track(new GameObject("Elpy"));
        go.transform.position = at;
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity
        {
            Id = ObjectIdElpy,
            Name = "Elpy",
            EntityType = EntityType.Monster,
            IsRunning = true,
        };
        mob.Stats = new Stats();
        mob.Stats.RunRealSpeed = 120f;
        mob.Stats.WalkRealSpeed = 40f;
        mob.UpdateNpcRunningSpd(120f);
        mob.UpdateWalkSpeed(40f);
        mob.Running = true;
        _entities.RegisterNpc(ObjectIdElpy, mob);
        _apply.OnEntityRegistered(ObjectIdElpy);
        NoteWire(ObjectIdElpy);
        return mob;
    }

    NpcEntity RegisterGuard(Vector3 at)
    {
        var go = Track(new GameObject("guard"));
        go.transform.position = at;
        var npc = go.AddComponent<NpcEntity>();
        npc.Identity = new EntityIdentity
        {
            Id = ObjectIdGuard,
            Name = "Guard",
            EntityType = EntityType.NPC,
            IsRunning = true,
        };
        npc.Stats = new Stats();
        PawnMoveSpeed.Apply(npc.Stats, 120f, 48f, templateChanged: true);
        npc.Running = false;
        _entities.RegisterNpc(ObjectIdGuard, npc);
        _apply.OnEntityRegistered(ObjectIdGuard);
        NoteWire(ObjectIdGuard);
        return npc;
    }

    MonsterEntity RegisterMob(Vector3 at)
    {
        var go = Track(new GameObject("gremlin"));
        go.transform.position = at;
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity
        {
            Id = ObjectIdMob,
            Name = "mob",
            EntityType = EntityType.Monster,
            IsRunning = true,
        };
        mob.Stats = new Stats();
        mob.Stats.RunRealSpeed = 120f;
        mob.Stats.WalkRealSpeed = 40f;
        mob.UpdateNpcRunningSpd(120f);
        mob.UpdateWalkSpeed(40f);
        mob.Running = true;
        _entities.RegisterNpc(ObjectIdMob, mob);
        _apply.OnEntityRegistered(ObjectIdMob);
        NoteWire(ObjectIdMob);
        return mob;
    }

    [Test]
    public void Elpy_named_entity_applies_MoveState_and_starts_locomotion()
    {
        Vector3 at = new Vector3(0f, 0f, 0f);
        RegisterElpy(at);
        Vector3 dest = at + new Vector3(5f, 0f, 0f);
        ApplyMoveState(ObjectIdElpy, at, dest);

        Entity elpy = _world.GetEntityNoLockSync(ObjectIdElpy);
        Assert.NotNull(elpy);
        Assert.AreEqual(EntityActionKind.Move, elpy.ActionSlot.Action);
        Assert.AreEqual(1, _moves.AddCount);
        Assert.AreEqual(ObjectIdElpy, _moves.LastAddId);
    }

    [Test]
    public void TrySnapUserToPacket_large_horizontal_desync_keeps_client_XZ()
    {
        var go = Track(new GameObject("far-wire"));
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = 317_911, EntityType = EntityType.Monster };
        const float x = 1f;
        const float z = 2f;
        go.transform.position = new Vector3(x, 0f, z);
        Vector3 farWire = new Vector3(x + 8f, 0f, z + 6f);

        L2PawnRange.TrySnapUserToPacket(mob, farWire, "Attack pos");

        Assert.AreEqual(x, go.transform.position.x, 1e-6f);
        Assert.AreEqual(z, go.transform.position.z, 1e-6f);
    }

    [Test]
    public void MoveState_server_origin_far_ahead_starts_locomotion_without_horizontal_teleport()
    {
        Vector3 at = Vector3.zero;
        RegisterMob(at);
        Vector3 serverOrigin = at + new Vector3(12f, 0f, 5f);
        Vector3 dest = serverOrigin + new Vector3(2f, 0f, 0f);
        ApplyMoveState(ObjectIdMob, serverOrigin, dest);

        MonsterEntity mob = (MonsterEntity)_world.GetEntityNoLockSync(ObjectIdMob);
        Assert.AreEqual(EntityActionKind.Move, mob.ActionSlot.Action);
        Assert.LessOrEqual(VectorUtils.Distance2D(Vector3.zero, mob.transform.position), 0.001f);
        Assert.AreEqual(1, _moves.AddCount);
    }

    [Test]
    public void TrySnapUserToPacket_height_only_keeps_XZ_exact_when_horizontally_inside_threshold()
    {
        Track(WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();
        float deckTop = 10f;
        var go = Track(new GameObject("y-only"));
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = 317_910, EntityType = EntityType.Monster };
        mob.Identity.NoteLastValidGroundY(deckTop);
        const float x = 1.234f;
        const float z = -2.345f;
        go.transform.position = new Vector3(x, deckTop, z);
        Vector3 wireLow = new Vector3(x, deckTop - 0.10f, z);

        bool snapped = L2PawnRange.TrySnapUserToPacket(mob, wireLow, "test");

        Assert.IsTrue(snapped);
        Assert.AreEqual(x, go.transform.position.x, 1e-6f, "X must not change on Y-only correction");
        Assert.AreEqual(z, go.transform.position.z, 1e-6f, "Z must not change on Y-only correction");
        Assert.AreEqual(deckTop, go.transform.position.y, 1e-3f);
    }

    [Test]
    public void ApplyMoveState_fills_Unity_run_speed_for_guard_when_only_RunRealSpeed_was_set()
    {
        Vector3 at = Vector3.zero;
        NpcEntity guard = RegisterGuard(at);
        Assert.Less(guard.Stats.UnitySpeedRun, 0.001f);

        Vector3 dest = at + new Vector3(3f, 0f, 0f);
        ApplyMoveState(ObjectIdGuard, at, dest, running: true);

        Assert.IsTrue(guard.Running);
        Assert.IsTrue(guard.Identity.IsRunning);
        Assert.Greater(guard.Stats.UnitySpeedRun, 0.5f);
    }

    [Test]
    public void Guard_Elpy_and_mob_MoveState_aligned_origin_does_not_horizontally_jump_on_apply()
    {
        float runSpeed = 4f;
        float maxApplyJump = 0.001f;
        AssertNoHorizontalJumpOnMoveState(RegisterGuard(Vector3.zero), ObjectIdGuard, runSpeed, maxApplyJump);
        AssertNoHorizontalJumpOnMoveState(RegisterElpy(Vector3.zero), ObjectIdElpy, runSpeed, maxApplyJump);
        AssertNoHorizontalJumpOnMoveState(RegisterMob(Vector3.zero), ObjectIdMob, runSpeed, maxApplyJump);
    }

    void AssertNoHorizontalJumpOnMoveState(Entity entity, int objectId, float runSpeed, float maxApplyJump)
    {
        entity.Stats.RunRealSpeed = runSpeed;
        entity.UpdateNpcRunningSpd(runSpeed);
        entity.Running = true;
        Vector3 pos = entity.transform.position;
        for (int i = 0; i < 4; i++)
        {
            Vector3 before = entity.transform.position;
            Vector3 dest = pos + new Vector3(0.5f, 0f, 0f);
            ApplyMoveState(objectId, pos, dest);
            float jump = VectorUtils.Distance2D(before, entity.transform.position);
            Assert.LessOrEqual(jump, maxApplyJump,
                entity.name + ": MoveState apply must not teleport horizontally when origin matches the pawn");
            pos = entity.transform.position;
        }
    }

    [Test]
    public void Attack_with_aligned_attacker_pos_does_not_horizontally_jump_on_enter()
    {
        Vector3 at = new Vector3(2f, 0f, 1f);
        MonsterEntity mob = RegisterMob(at);
        Vector3 dest = at + new Vector3(3f, 0f, 0f);
        ApplyMoveState(ObjectIdMob, at, dest);

        PlayerEntity target = Track(new GameObject("target")).AddComponent<PlayerEntity>();
        target.Identity = new EntityIdentity { Id = 317_920 };
        target.transform.position = dest;
        _entities.RegisterNpc(target.Identity.Id, target);
        mob.AttackTarget = target.transform;
        mob.ActionSlot.Target = target;

        Vector3 attackerPkt = mob.transform.position;
        var dto = new AttackDto();
        dto.InitFromNet(ObjectIdMob, target.Identity.Id, 1, 0,
            (int)VectorUtils.ConvertPosUnityToL2j(attackerPkt).x,
            (int)VectorUtils.ConvertPosUnityToL2j(attackerPkt).y,
            (int)VectorUtils.ConvertPosUnityToL2j(attackerPkt).z,
            0, 0, 0);

        Vector3 before = mob.transform.position;
        _actions.Set(mob, EntityActionKind.Attack, dto);
        float jump = VectorUtils.Distance2D(before, mob.transform.position);
        Assert.LessOrEqual(jump, 0.001f);
    }

    [Test]
    public void PositionCorrection_still_hard_snaps_NPC_position()
    {
        Vector3 at = new Vector3(1f, 0f, 2f);
        NpcEntity guard = RegisterGuard(at);
        Vector3 jumpTo = new Vector3(40f, 0f, 50f);
        _apply.ApplyPositionCorrection(ObjectIdGuard, jumpTo, heading: -1);
        Assert.AreEqual(jumpTo.x, guard.transform.position.x, 1e-3f);
        Assert.AreEqual(jumpTo.z, guard.transform.position.z, 1e-3f);
    }

    static GameObject WalkSlab(string name, Vector3 center, Vector3 scale)
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = name;
        slab.layer = layer;
        slab.transform.position = center;
        slab.transform.localScale = scale;
        return slab;
    }
}