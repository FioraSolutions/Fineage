using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>#3179: NetMainThreadPump MoveState coalesce keeps first origin / last destination (refs #3179).</summary>
public sealed class MoveStateCoalesce3179EditModeTests
{
    const ulong Entity = 31_790;
    const uint GenA = 3;
    const uint GenB = 7;
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Test]
    public void Pump_two_consecutive_MoveState_coalesces_to_first_origin_last_dest()
    {
        MoveStateMsg seen = null;
        var pump = new NetMainThreadPump();
        var anchorA = MoveAnchor(100, 1, 1000);
        var anchorB = MoveAnchor(500, 2, 2000);

        pump.Post(() => seen = (MoveStateMsg)anchorB.Body, NetOpcode.MoveState, anchorA.Body, anchorA);
        pump.Post(() => seen = (MoveStateMsg)anchorB.Body, NetOpcode.MoveState, anchorB.Body, anchorB);

        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();

        Assert.NotNull(seen);
        Assert.AreEqual(100, seen.OriginX);
        Assert.AreEqual(2000, seen.DestX);
    }

    [Test]
    public void Pump_three_consecutive_MoveState_coalesces_to_first_origin_last_dest()
    {
        MoveStateMsg seen = null;
        var pump = new NetMainThreadPump();
        var anchorA = MoveAnchor(10, 1, 100);
        var anchorB = MoveAnchor(20, 2, 200);
        var anchorC = MoveAnchor(30, 3, 300);

        pump.Post(() => { }, NetOpcode.MoveState, anchorA.Body, anchorA);
        pump.Post(() => { }, NetOpcode.MoveState, anchorB.Body, anchorB);
        pump.Post(() => seen = (MoveStateMsg)anchorC.Body, NetOpcode.MoveState, anchorC.Body, anchorC);

        Assert.AreEqual(2, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();

        Assert.AreEqual(10, seen.OriginX);
        Assert.AreEqual(300, seen.DestX);
    }

    [Test]
    public void Pump_different_entity_generation_does_not_carry_prior_origin()
    {
        MoveStateMsg seen = null;
        var pump = new NetMainThreadPump();
        var genA = MoveAnchor(1, 1, 10, GenA);
        var genB = MoveAnchor(99, 5, 50, GenB);

        pump.Post(() => { }, NetOpcode.MoveState, genA.Body, genA);
        pump.Post(() => seen = (MoveStateMsg)genB.Body, NetOpcode.MoveState, genB.Body, genB);

        pump.DrainFrame();

        Assert.AreEqual(99, seen.OriginX);
        Assert.AreEqual(50, seen.DestX);
    }

    [Test]
    public void Pump_PositionCorrection_between_MoveStates_breaks_origin_merge()
    {
        MoveStateMsg seenMove2 = null;
        var pump = new NetMainThreadPump();
        var move1 = MoveAnchor(1, 0, 10);
        var correction = new ZoneApplyPacket
        {
            Opcode = NetOpcode.PositionCorrection,
            Body = new PositionCorrectionMsg { EntityValue = Entity, EntityGeneration = GenA, X = 5 },
        };
        var move2 = MoveAnchor(77, 8, 88);

        pump.Post(() => { }, NetOpcode.MoveState, move1.Body, move1);
        pump.Post(() => { }, NetOpcode.PositionCorrection, correction.Body, correction);
        pump.Post(() => seenMove2 = (MoveStateMsg)move2.Body, NetOpcode.MoveState, move2.Body, move2);

        Assert.AreEqual(0, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();

        Assert.AreEqual(77, seenMove2.OriginX);
        Assert.AreEqual(88, seenMove2.DestX);
    }

    [Test]
    public void Pump_TeleportToLocation_between_MoveStates_breaks_origin_merge()
    {
        MoveStateMsg seenMove2 = null;
        var pump = new NetMainThreadPump();
        var move1 = MoveAnchor(1, 0, 10);
        var move2 = MoveAnchor(44, 6, 66);

        pump.Post(() => { }, NetOpcode.MoveState, move1.Body, move1);
        pump.Post(
            () => { },
            NetOpcode.TeleportToLocation,
            new TeleportToLocationNetMsg { ObjectId = (int)Entity, X = 0, Y = 0, Z = 0 });
        pump.Post(() => seenMove2 = (MoveStateMsg)move2.Body, NetOpcode.MoveState, move2.Body, move2);

        pump.DrainFrame();

        Assert.AreEqual(44, seenMove2.OriginX);
        Assert.AreEqual(66, seenMove2.DestX);
    }

    [Test]
    public void Pump_run_then_in_place_stop_does_not_inherit_chase_origin()
    {
        MoveStateMsg seen = null;
        var pump = new NetMainThreadPump();
        const int stopCell = 500;
        var run = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg
            {
                EntityValue = Entity,
                EntityGeneration = GenA,
                OriginX = 10,
                DestX = 200,
            },
        };
        var stop = new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg
            {
                EntityValue = Entity,
                EntityGeneration = GenA,
                OriginX = stopCell,
                OriginY = 0,
                OriginZ = 0,
                DestX = stopCell,
                DestY = 0,
                DestZ = 0,
            },
        };

        pump.Post(() => { }, NetOpcode.MoveState, run.Body, run);
        pump.Post(() => seen = (MoveStateMsg)stop.Body, NetOpcode.MoveState, stop.Body, stop);

        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();

        Assert.NotNull(seen);
        Assert.IsTrue(MovementWireStop.IsInPlaceMoveState(seen));
        Assert.AreEqual(stopCell, seen.OriginX);
        Assert.AreEqual(stopCell, seen.DestX);
        Assert.AreNotEqual(10, seen.OriginX, "stop must not keep the first chase origin");
    }

    [Test]
    public void Pump_PositionCorrection_barrier_on_one_entity_does_not_block_other_entity_coalesce()
    {
        const ulong entityA = Entity;
        const ulong entityB = 31_791;
        var pump = new NetMainThreadPump();
        MoveStateMsg seenB = null;

        var moveA1 = MoveAnchorFor(entityA, 1, 10);
        var moveB1 = MoveAnchorFor(entityB, 2, 20);
        var moveB2 = MoveAnchorFor(entityB, 3, 30);
        var correctionA = new ZoneApplyPacket
        {
            Opcode = NetOpcode.PositionCorrection,
            Body = new PositionCorrectionMsg { EntityValue = entityA, EntityGeneration = GenA, X = 5 },
        };

        pump.Post(() => { }, NetOpcode.MoveState, moveA1.Body, moveA1);
        pump.Post(() => { }, NetOpcode.MoveState, moveB1.Body, moveB1);
        pump.Post(() => { }, NetOpcode.PositionCorrection, correctionA.Body, correctionA);
        pump.Post(() => seenB = (MoveStateMsg)moveB2.Body, NetOpcode.MoveState, moveB2.Body, moveB2);

        Assert.AreEqual(1, pump.GetCoalescedCount(NetOpcode.MoveState));
        pump.DrainFrame();

        Assert.AreEqual(2, seenB.OriginX);
        Assert.AreEqual(30, seenB.DestX);
    }

    [Test]
    public void NetSession_OnZonePacket_coalesced_MoveState_applies_once_with_merged_wire()
    {
        var harness = new NetSessionMoveHarness();
        try
        {
            harness.RegisterMonster(Entity);

            InvokeOnZone(harness.Session, MoveWire(10, 1, 100));
            InvokeOnZone(harness.Session, MoveWire(20, 2, 200));
            InvokeOnZone(harness.Session, MoveWire(30, 3, 300));
            DrainMainThread(harness.Session);

            Assert.AreEqual(1, harness.Session.MoveStateApplyCountForTests);
            Assert.AreEqual(1, harness.Moves.AddCount);
            var dto = (CharMoveToLocationDto)harness.Mob.ActionSlot.Payload;
            Assert.NotNull(dto);
            Vector3 originL2 = VectorUtils.ConvertPosUnityToL2j(dto.OldPosition);
            Vector3 destL2 = VectorUtils.ConvertPosUnityToL2j(dto.NewPosition);
            Assert.AreEqual(10f, originL2.x, 0.5f);
            Assert.AreEqual(300f, destL2.x, 0.5f);
        }
        finally
        {
            harness.Dispose();
        }
    }

    static ZoneApplyPacket MoveAnchor(int originX, int midDestX, int lastDestX, uint gen = GenA) =>
        MoveAnchorFor(Entity, originX, lastDestX, gen);

    static ZoneApplyPacket MoveAnchorFor(ulong entity, int originX, int lastDestX, uint gen = GenA)
    {
        return new ZoneApplyPacket
        {
            Opcode = NetOpcode.MoveState,
            Body = new MoveStateMsg
            {
                EntityValue = entity,
                EntityGeneration = gen,
                OriginX = originX,
                DestX = lastDestX,
            },
        };
    }

    static MoveStateMsg MoveWire(int originX, int midDestX, int lastDestX, uint gen = GenA)
    {
        return new MoveStateMsg
        {
            EntityValue = Entity,
            EntityGeneration = gen,
            OriginX = originX,
            DestX = lastDestX,
        };
    }

    static void InvokeOnZone(NetSession session, MoveStateMsg msg)
    {
        var envelope = new PacketEnvelope
        {
            Opcode = NetOpcode.MoveState,
            Payload = NetCodec.EncodeMoveState(msg),
        };
        typeof(NetSession).GetMethod("OnZonePacket", Inst).Invoke(session, new object[] { envelope });
    }

    static void DrainMainThread(NetSession session)
    {
        var pump = (NetMainThreadPump)typeof(NetSession).GetField("_mainThread", Inst).GetValue(session);
        while (pump.Depth > 0)
            pump.DrainFrame();
    }

    sealed class NetSessionMoveHarness : System.IDisposable
    {
        static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
            "_moves",
            BindingFlags.Static | BindingFlags.NonPublic);

        readonly List<GameObject> _created = new List<GameObject>();
        readonly object _savedMoves;
        public readonly RecordingMoves Moves = new RecordingMoves();
        public readonly NetSession Session;
        public MonsterEntity Mob;

        public NetSessionMoveHarness()
        {
            ZoneWireEntityRegistry.Clear();
            _savedMoves = ControllerMovesField.GetValue(null);
            ControllerPacketServices.EditorClearMovesBinding();
            ControllerMovesField.SetValue(null, Moves);

            var entities = new WorldEntityRegistry<Entity>();
            var mgrGo = Track(new GameObject("gm-coalesce-3179"));
            var manager = mgrGo.AddComponent<GameManager>();
            manager.WorldSpawnReady = true;

            var worldGo = Track(new GameObject("world-coalesce-3179"));
            var world = worldGo.AddComponent<World>();
            typeof(World).GetField("_entities", Inst).SetValue(world, entities);

            var actions = new EntityActionMachine(null, new L2PawnYaw(), null, null, null);
            EntityActionPacketServices.Bind(actions: actions);
            var monsterApply = new MonsterWorldApply(actions);
            var apply = new WorldPacketApply(null, null, null, null, monsterApply, null, manager, null, null);
            typeof(World).GetField("_worldApply", Inst).SetValue(world, apply);

            var sink = new WorldDomainSink(apply, world, null);
            var sessionGo = Track(new GameObject("net-coalesce-3179"));
            Session = sessionGo.AddComponent<NetSession>();
            Session.BindDomainSink(sink);
            WorldApplyPacketServices.Bind(gameWorld: world, manager: manager, worldApply: apply);
            ControllerPacketServices.Bind(gameWorld: world);
        }

        public void RegisterMonster(ulong objectId)
        {
            int id = (int)objectId;
            var go = Track(new GameObject("mob-" + id));
            go.transform.position = Vector3.zero;
            var mob = go.AddComponent<MonsterEntity>();
            mob.Identity = new EntityIdentity
            {
                Id = id,
                Name = "CoalesceMob",
                EntityType = EntityType.Monster,
                IsRunning = true,
            };
            mob.Stats = new Stats();
            mob.Stats.RunRealSpeed = 120f;
            mob.Stats.WalkRealSpeed = 40f;
            mob.UpdateNpcRunningSpd(120f);
            mob.UpdateWalkSpeed(40f);
            mob.Running = true;
            Mob = mob;
            var entities = (WorldEntityRegistry<Entity>)typeof(World).GetField("_entities", Inst)
                .GetValue(WorldApplyPacketServices.GameWorld);
            entities.RegisterNpc(id, mob);
            var apply = WorldApplyPacketServices.WorldApply;
            apply.OnEntityRegistered(id);
            ZoneWireEntityRegistry.NoteWirePresence(id, GenA);
            ZoneWireEntityRegistry.NoteLocalInstanceBound(id);
        }

        GameObject Track(GameObject go)
        {
            _created.Add(go);
            return go;
        }

        public void Dispose()
        {
            EntityActionPacketServices.Bind(actions: null);
            ControllerPacketServices.EditorClearGameWorldBinding();
            ControllerPacketServices.EditorClearMovesBinding();
            WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
            ControllerMovesField.SetValue(null, _savedMoves);
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                    Object.DestroyImmediate(_created[i]);
            }

            ZoneWireEntityRegistry.Clear();
        }
    }

    sealed class RecordingMoves : IMoveAllCharacters
    {
        public int AddCount;

        public void AddMoveData(int id, MovementData data)
        {
            AddCount++;
        }

        public void CancelMove(int objId) { }

        public MovementData GetMove(int objId) => null;

        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }
}