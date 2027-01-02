using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3179 part 2 — chase interpolation, deferred melee, pump coalesce, snap bounds.</summary>
public sealed class MobAggroChase3179EditModeTests
{
    const int MobId = 317_931;
    const int HeroId = 317_932;
    const int RemoteUserId = 317_933;
    const uint WireGen = 5;
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    GameObject _worldGo;
    GameObject _mgrGo;
    GameObject _sessionGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    EntityActionMachine _actions;
    NetSession _session;
    RecordingMoves _moves;
    HitManager _hits;
    CombatFacingService _savedFacing;
    object _savedControllerMoves;
    readonly List<GameObject> _created = new List<GameObject>();

    sealed class RecordingMoves : IMoveAllCharacters
    {
        readonly Dictionary<int, MovementData> _active = new Dictionary<int, MovementData>();
        public int AddCount;

        public void AddMoveData(int id, MovementData data)
        {
            AddCount++;
            _active[id] = data;
        }

        public void CancelMove(int objId)
        {
            if (_active.TryGetValue(objId, out MovementData data) && data != null)
                data.SetIsMove(false);
        }

        public MovementData GetMove(int objId) =>
            _active.TryGetValue(objId, out MovementData data) ? data : null;

        public bool IsMoving(int objId) =>
            _active.TryGetValue(objId, out MovementData data) && data != null && data.IsMove();

        public void Forget(int objId) => _active.Remove(objId);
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
        GameObject facingGo = Track(new GameObject("facing-3179-p2"));
        var facing = facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", Inst)?.SetValue(facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: facing);

        _mgrGo = Track(new GameObject("gm-3179-p2"));
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        _worldGo = Track(new GameObject("world-3179-p2"));
        _world = _worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);

        _actions = new EntityActionMachine(null, new L2PawnYaw(), null, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        _apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(_actions), null, manager, null, null);
        typeof(World).GetField("_worldApply", Inst).SetValue(_world, _apply);

        _hits = Track(new GameObject("hits-3179")).AddComponent<HitManager>();
        typeof(HitManager).GetField("_world", Inst)?.SetValue(_hits, _world);
        HitPacketServices.Bind(hits: _hits);

        _sessionGo = Track(new GameObject("net-3179-p2"));
        _session = _sessionGo.AddComponent<NetSession>();
        _session.BindDomainSink(new WorldDomainSink(_apply, _world, null));

        WorldApplyPacketServices.Bind(gameWorld: _world, manager: manager, worldApply: _apply);
        ControllerPacketServices.Bind(gameWorld: _world);
    }

    [TearDown]
    public void TearDown()
    {
        HitPacketServices.Bind(hits: null);
        CombatPacketServices.Bind(facing: _savedFacing);
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ControllerMovesField.SetValue(null, _savedControllerMoves);
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
        ZoneWireEntityRegistry.Clear();
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _created.Add(go);
        return go;
    }

    static void NoteWire(int objectId)
    {
        ZoneWireEntityRegistry.NoteWirePresence(objectId, WireGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
    }

    MonsterEntity RegisterMob(Vector3 at)
    {
        var go = Track(new GameObject("mob-chase"));
        go.transform.position = at;
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity
        {
            Id = MobId,
            EntityType = EntityType.Monster,
            IsRunning = true,
        };
        mob.Stats = new Stats();
        mob.Stats.RunRealSpeed = 120f;
        mob.UpdateNpcRunningSpd(120f);
        mob.Running = true;
        _entities.RegisterNpc(MobId, mob);
        _apply.OnEntityRegistered(MobId);
        NoteWire(MobId);
        return mob;
    }

    void ApplyMoveState(int objectId, Vector3 origin, Vector3 dest)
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
            Running = true,
        };
        typeof(NetSession).GetMethod("ApplyMoveState", Inst).Invoke(_session, new object[] { msg });
    }

    static MoveToPawnDto MakeMoveToPawn(int objId, int tarId, Vector3 objPosUnity, float stopMeters)
    {
        var dto = new MoveToPawnDto();
        typeof(MoveToPawnDto).GetField("_objectId", Inst).SetValue(dto, objId);
        typeof(MoveToPawnDto).GetField("_targetId", Inst).SetValue(dto, tarId);
        typeof(MoveToPawnDto).GetField("_objPos", Inst).SetValue(dto, objPosUnity);
        typeof(MoveToPawnDto).GetField("_distance", Inst).SetValue(dto, stopMeters);
        return dto;
    }

    static AttackDto MakeAttack(int attackerId, int targetId, Vector3 attackerPos, int damage = 7)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(attackerPos);
        var dto = new AttackDto();
        dto.InitFromNet(attackerId, targetId, damage, 0, (int)l2.x, (int)l2.y, (int)l2.z, 0, 0, 0);
        return dto;
    }

    PlayerEntity RegisterHero(Vector3 at)
    {
        var go = Track(new GameObject("hero"));
        go.transform.position = at;
        var hero = go.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = HeroId };
        _entities.RegisterNpc(HeroId, hero);
        return hero;
    }

    [Test]
    public void Aggro_chain_defers_swing_then_flushes_at_range_and_clears_on_new_action()
    {
        Vector3 spawn = Vector3.zero;
        MonsterEntity mob = RegisterMob(spawn);
        Vector3 melee = spawn + new Vector3(8f, 0f, 0f);
        PlayerEntity hero = RegisterHero(melee);
        ApplyMoveState(MobId, melee, melee + new Vector3(0.2f, 0f, 0f));

        _actions.Set(mob, EntityActionKind.Attack, MakeAttack(MobId, HeroId, melee));
        Assert.NotNull(mob.ActionSlot.DeferredRemoteMeleeAttack);
        Assert.AreEqual(0, mob.ActionSlot.AttackSwingId);
        Assert.AreEqual(0, RemoteMeleeBookedCount());
        Assert.IsTrue(_moves.IsMoving(MobId));

        mob.transform.position = melee;
        _moves.CancelMove(MobId);
        EntityActionAttack.TryFlushDeferredRemoteMelee(mob);
        Assert.IsNull(mob.ActionSlot.DeferredRemoteMeleeAttack);
        Assert.AreEqual(1, mob.ActionSlot.AttackSwingId);
        Assert.AreEqual(1, RemoteMeleeBookedCount());

        _actions.Set(mob, EntityActionKind.Attack, MakeAttack(MobId, HeroId, spawn + new Vector3(8f, 0f, 0f)));
        Assert.NotNull(mob.ActionSlot.DeferredRemoteMeleeAttack);
        _actions.Set(mob, EntityActionKind.Move, MakeMoveToPawn(MobId, HeroId, spawn, 1f));
        Assert.Null(mob.ActionSlot.DeferredRemoteMeleeAttack);
    }

    [Test]
    public void Deferred_melee_cleared_when_target_dies()
    {
        Vector3 melee = new Vector3(8f, 0f, 0f);
        MonsterEntity mob = RegisterMob(Vector3.zero);
        PlayerEntity hero = RegisterHero(melee);
        ApplyMoveState(MobId, melee, melee);
        _actions.Set(mob, EntityActionKind.Attack, MakeAttack(MobId, HeroId, melee));
        Assert.NotNull(mob.ActionSlot.DeferredRemoteMeleeAttack);

        hero.SetDead(true);
        var attackProcess = new EntityActionAttack(new L2PawnYaw());
        attackProcess.Tick(mob);
        Assert.Null(mob.ActionSlot.DeferredRemoteMeleeAttack);
    }

    [Test]
    public void MoveToPawn_visually_near_server_far_still_starts_chase()
    {
        MonsterEntity mob = RegisterMob(Vector3.zero);
        PlayerEntity hero = RegisterHero(Vector3.zero);
        Vector3 serverOrigin = new Vector3(8f, 0f, 0f);
        _actions.Set(mob, EntityActionKind.Move, MakeMoveToPawn(MobId, HeroId, serverOrigin, 1f));
        Assert.IsTrue(_moves.IsMoving(MobId) || _moves.AddCount > 0);
        Assert.Less(VectorUtils.Distance2D(Vector3.zero, mob.transform.position), 0.2f);
    }

    [Test]
    public void Preserve_chase_visual_keeps_local_deck_Y_not_distant_packet_Y()
    {
        Track(WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f)));
        Physics.SyncTransforms();
        float deckTop = 10f;
        MonsterEntity mob = RegisterMob(new Vector3(1f, deckTop, 1f));
        Vector3 lowWire = new Vector3(9f, 2f, 1f);
        bool snapped = L2PawnRange.TrySnapUserToPacket(
            mob,
            lowWire,
            "test",
            preserveVisualWhenFar: L2PawnRange.ShouldPreserveChaseVisual(mob, lowWire));
        Assert.IsTrue(snapped);
        Assert.AreEqual(deckTop, mob.transform.position.y, 0.05f);
        Assert.AreEqual(1f, mob.transform.position.x, 1e-3f);
    }

    [Test]
    public void Remote_user_entity_still_snaps_on_large_drift()
    {
        var go = Track(new GameObject("remote-user"));
        var user = go.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = RemoteUserId, EntityType = EntityType.User };
        go.transform.position = Vector3.zero;
        Vector3 wire = new Vector3(6f, 0f, 0f);
        Assert.IsFalse(L2PawnRange.ShouldPreserveChaseVisual(user, wire));
        L2PawnRange.TrySnapUserToPacket(user, wire, "remote move");
        Assert.Greater(VectorUtils.Distance2D(Vector3.zero, go.transform.position), 5f);
    }

    [Test]
    public void Drift_beyond_chase_visual_cap_still_hard_snaps_creature()
    {
        MonsterEntity mob = RegisterMob(Vector3.zero);
        float beyond = L2PawnRange.ChaseVisualMaxDriftMetersStatic() + 4f;
        Vector3 wire = new Vector3(beyond, 0f, 0f);
        Assert.IsFalse(L2PawnRange.ShouldPreserveChaseVisual(mob, wire));
        L2PawnRange.TrySnapUserToPacket(
            mob,
            wire,
            "huge desync",
            preserveVisualWhenFar: false);
        Assert.Greater(mob.transform.position.x, beyond - 1f);
    }

    [Test]
    public void Pump_coalesced_MoveState_uses_first_origin_and_last_destination()
    {
        const ulong entity = 317_940;
        var pump = new NetMainThreadPump();
        MoveStateMsg applied = null;

        void Post(int originX, int destX)
        {
            var msg = new MoveStateMsg
            {
                EntityValue = entity,
                EntityGeneration = WireGen,
                OriginX = originX,
                OriginY = 100,
                OriginZ = 0,
                DestX = destX,
                DestY = 100,
                DestZ = 0,
                Running = true,
            };
            var anchor = new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = msg };
            pump.Post(() => applied = (MoveStateMsg)anchor.Body, NetOpcode.MoveState, msg, anchor);
        }

        Post(10_000, 10_500);
        Post(80_000, 81_000);
        while (pump.Depth > 0)
            pump.DrainFrame();

        Assert.NotNull(applied);
        Assert.AreEqual(10_000, applied.OriginX);
        Assert.AreEqual(81_000, applied.DestX);
    }

    [Test]
    public void MergeMoveState_unit_first_origin_last_dest()
    {
        var first = new MoveStateMsg { OriginX = 1, DestX = 2, EntityValue = 9 };
        var last = new MoveStateMsg { OriginX = 99, DestX = 200, EntityValue = 9, Running = false };
        MoveStateMsg merged = NetPacketCoalesceMerge.MergeMoveState(first, last);
        Assert.AreEqual(1, merged.OriginX);
        Assert.AreEqual(200, merged.DestX);
        Assert.IsFalse(merged.Running);
    }

    int RemoteMeleeBookedCount()
    {
        var field = typeof(HitManager).GetField("_remoteHits", Inst);
        var dict = field?.GetValue(_hits) as System.Collections.IDictionary;
        return dict?.Count ?? 0;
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