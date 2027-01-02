using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2973: server wire stop (in-place MoveState / inbound StopMove) must halt locomotion; pickup gait lock uses authored PicItem seconds.
/// </summary>
public sealed class StopMovePickup2973EditModeTests
{
    const int UserObjectId = 2973102;
    const uint WireGen = 2;
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    sealed class CancelRecordingMoves : IMoveAllCharacters
    {
        public readonly List<int> CancelledIds = new List<int>();

        public void AddMoveData(int id, MovementData data) { }
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => true;
        public void Forget(int objId) { }
        public void ReplayUserGait(int objId) { }
        public void CancelMove(int objId) => CancelledIds.Add(objId);
    }

    GameObject _worldGo;
    GameObject _sessionGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    WorldPacketApply _apply;
    EntityActionMachine _actions;
    NetSession _session;
    WorldDomainSink _sink;
    CancelRecordingMoves _moves;
    object _savedMoves;

    [SetUp]
    public void SetUp()
    {
        ZoneWireEntityRegistry.Clear();
        _savedMoves = typeof(ControllerPacketServices).GetField("_moves", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
        ControllerPacketServices.EditorClearMovesBinding();
        _moves = new CancelRecordingMoves();
        typeof(ControllerPacketServices).GetField("_moves", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, _moves);

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = new GameObject("world-2973-stop");
        _world = _worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);

        _actions = new EntityActionMachine(null, new L2PawnYaw(), null, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        var userApply = new UserWorldApply(_actions);
        _apply = new WorldPacketApply(null, null, userApply, null, null, null, null, null, null);
        typeof(World).GetField("_worldApply", Inst).SetValue(_world, _apply);

        _sink = new WorldDomainSink(_apply, _world, null);
        _sessionGo = new GameObject("session-2973-stop");
        _session = _sessionGo.AddComponent<NetSession>();
        _session.BindDomainSink(_sink);

        WorldApplyPacketServices.Bind(gameWorld: _world, worldApply: _apply);
        ControllerPacketServices.Bind(gameWorld: _world, moves: _moves);
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.Bind(gameWorld: null, worldApply: null);
        ControllerPacketServices.Bind(gameWorld: null);
        typeof(ControllerPacketServices).GetField("_moves", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, _savedMoves);
        ZoneWireEntityRegistry.Clear();
        if (_sessionGo != null)
            Object.DestroyImmediate(_sessionGo);
        if (_worldGo != null)
            Object.DestroyImmediate(_worldGo);
    }

    void DrainSessionPump()
    {
        object mainThread = typeof(NetSession).GetField("_mainThread", Inst).GetValue(_session);
        MethodInfo drain = mainThread.GetType().GetMethod("DrainFrame", Inst);
        Assert.IsNotNull(drain);
        for (int i = 0; i < 8; i++)
            drain.Invoke(mainThread, null);
    }

    static void NoteWire(int objectId)
    {
        ZoneWireEntityRegistry.NoteWirePresence(objectId, WireGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
    }

    UserEntity RegisterRemoteUser(int objectId, Vector3 at)
    {
        var go = new GameObject("user_" + objectId);
        go.transform.position = at;
        var user = go.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User };
        user.Running = true;
        _entities.RegisterPlayer(objectId, user);
        NoteWire(objectId);
        return user;
    }

    static MoveStateMsg InPlaceStop(int objectId, Vector3 unityAt, bool running = true)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityAt);
        return new MoveStateMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = WireGen,
            OriginX = (int)l2.x,
            OriginY = (int)l2.y,
            OriginZ = (int)l2.z,
            DestX = (int)l2.x,
            DestY = (int)l2.y,
            DestZ = (int)l2.z,
            Running = running,
        };
    }

    [Test]
    public void MovementWireStop_detects_in_place_MoveState()
    {
        var msg = InPlaceStop(UserObjectId, Vector3.zero);
        Assert.IsTrue(MovementWireStop.IsInPlaceMoveState(msg));
        msg.DestX += 1;
        Assert.IsFalse(MovementWireStop.IsInPlaceMoveState(msg));
    }

    [Test]
    public void ApplyMoveState_in_place_routes_to_wire_stop_not_move()
    {
        Vector3 at = new Vector3(10f, 0f, 5f);
        RegisterRemoteUser(UserObjectId, at);
        _moves.CancelledIds.Clear();

        typeof(NetSession).GetMethod("ApplyMoveState", Inst).Invoke(_session, new object[] { InPlaceStop(UserObjectId, at) });
        DrainSessionPump();

        Assert.AreEqual(0, _session.MoveStateApplyCountForTests);
        Assert.AreEqual(1, _session.WireStopApplyCountForTests);
        Assert.Contains(UserObjectId, _moves.CancelledIds);
    }

    [Test]
    public void NetZoneDispatch_StopMove_opcode_applies_wire_stop()
    {
        Vector3 at = new Vector3(4f, 0f, 2f);
        RegisterRemoteUser(UserObjectId, at);
        _moves.CancelledIds.Clear();

        var dispatch = (NetZoneDispatch)typeof(NetSession).GetField("_zoneDispatch", Inst).GetValue(_session);
        var packet = new ZoneApplyPacket
        {
            Opcode = NetOpcode.StopMove,
            Body = InPlaceStop(UserObjectId, at),
        };
        dispatch.Handle(packet);
        DrainSessionPump();

        Assert.AreEqual(1, _session.WireStopApplyCountForTests);
        Assert.Contains(UserObjectId, _moves.CancelledIds);
    }

    [Test]
    public void NetZonePacketDecoder_StopMove_decodes_MoveState_payload()
    {
        byte[] payload = NetCodec.EncodeMoveState(InPlaceStop(UserObjectId, Vector3.one));
        var envelope = new PacketEnvelope { Opcode = NetOpcode.StopMove, Payload = payload };
        ZoneApplyPacket decoded = NetZonePacketDecoder.Decode(envelope);
        Assert.IsInstanceOf<MoveStateMsg>(decoded.Body);
    }

    [Test]
    public void PickupAuthoredSeconds_uses_clip_length_not_fallback()
    {
        const float clip = 0.67f;
        Assert.AreEqual(clip, AnimPlayback.PickupAuthoredSeconds(clip), 1e-5f);
        Assert.AreEqual(AnimPlayback.PickupFallbackSeconds, AnimPlayback.PickupAuthoredSeconds(0f), 1e-5f);
    }

    [Test]
    public void BeginAuthoredPickup_defers_gait_until_authored_window_elapses()
    {
        var user = new GameObject("u").AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = UserObjectId };
        PickupGestureLocomotionDefer.BeginAuthoredPickup(UserObjectId, 0.4f);
        Assert.IsTrue(PickupGestureLocomotionDefer.ShouldDefer(user));
    }
}