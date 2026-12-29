using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #2990: clear click attack latch on inbound <see cref="NetOpcode.AttackRefused"/>.</summary>
public sealed class AttackRefusedLatch2990EditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
    const int LocalId = 1;
    const int MobId = 42_001;
    const int WhitePlayerId = 42_002;

    readonly List<GameObject> _objects = new List<GameObject>();
    NetSession _session;
    NetSession _previousSession;
    TargetManager _targets;
    TargetManager _previousTargets;
    World _world;
    WorldEntityRegistry<Entity> _registry;
    PlayerEntity _local;

    [SetUp]
    public void SetUp()
    {
        OutboundAttackRequestTracker.Reset();

        _previousSession = NetworkingPacketServices.BoundSession;
        _previousTargets = ControllerPacketServices.Targets;
        ConnectionHealth.ResetForTests();

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv)?.Invoke(_session, null);
        typeof(NetSession).GetProperty("SessionObjectId", BindingFlags.Instance | BindingFlags.Public)
            ?.SetValue(_session, LocalId);
        NetworkingPacketServices.Bind(session: _session);

        _registry = new WorldEntityRegistry<Entity>();
        _world = NewObject("RefusedLatchWorld").AddComponent<World>();
        typeof(World).GetField("_entities", Priv).SetValue(_world, _registry);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: _world);
        ControllerPacketServices.Bind(gameWorld: _world);

        _targets = NewObject("RefusedLatchTargets").AddComponent<TargetManager>();
        SetField(_targets, "_spawned", new SpawnedEntityCatalog(_registry));
        ControllerPacketServices.Bind(targets: _targets);
        TargetPacketServices.Bind(_targets);
        ActionPacketServices.Bind(targets: _targets);

        var localGo = NewObject("LocalHero");
        _local = localGo.AddComponent<PlayerEntity>();
        _local.Identity = new EntityIdentity { Id = LocalId };
        DomainPacketServices.Bind(localPlayer: _local);

        ZoneCommands.Bind(new FineageZoneTransport());
    }

    [TearDown]
    public void TearDown()
    {
        OutboundAttackRequestTracker.Reset();
        ZoneCommands.Unbind();
        NetworkingPacketServices.Bind(session: _previousSession);
        ControllerPacketServices.Bind(targets: _previousTargets);

        foreach (GameObject go in _objects)
        {
            if (go != null)
                Object.DestroyImmediate(go);
        }
        _objects.Clear();
    }

    [Test]
    public void Wire_frame_decodes_AttackRefused_through_zone_decoder()
    {
        byte[] payload = NetCodec.EncodeAttackRefused(new AttackRefusedNetMsg
        {
            TargetObjectId = WhitePlayerId,
            Forced = 0,
            AttackActive = 0
        });

        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(new PacketEnvelope
        {
            Opcode = NetOpcode.AttackRefused,
            Payload = payload
        });

        var msg = packet.Body as AttackRefusedNetMsg;
        Assert.IsNotNull(msg);
        Assert.AreEqual(WhitePlayerId, msg.TargetObjectId);
        Assert.AreEqual(0, msg.Forced);
        Assert.AreEqual(0, msg.AttackActive);
        Assert.AreEqual(6, payload.Length);
    }

    [Test]
    public async Task Refused_unforced_attack_clears_latch_and_keeps_target_selection()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);
        DispatchRefused(WhitePlayerId, forced: 0, attackActive: 0);

        Assert.IsFalse(_targets.IsAttackTargetSet());
        Assert.AreEqual(WhitePlayerId, _local.TargetId);
    }

    [Test]
    public async Task AttackActive_one_keeps_latch()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);
        DispatchRefused(WhitePlayerId, forced: 0, attackActive: 1);

        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    [Test]
    public async Task Mismatched_forced_tail_is_ignored()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);
        DispatchRefused(WhitePlayerId, forced: 1, attackActive: 0);

        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    [Test]
    public async Task Different_selected_target_is_ignored()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SpawnMonster(MobId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);

        SelectAndLatch(MobId);
        DispatchRefused(WhitePlayerId, forced: 0, attackActive: 0);

        Assert.IsTrue(_targets.IsAttackTargetSet(), "refusal for a stale target must not clear current latch");
        Assert.AreEqual(MobId, _local.TargetId);
    }

    [Test]
    public async Task Mismatched_target_object_id_is_ignored()
    {
        SpawnMonster(MobId);
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);
        DispatchRefused(MobId, forced: 0, attackActive: 0);

        Assert.IsTrue(_targets.IsAttackTargetSet());
        Assert.AreEqual(WhitePlayerId, _local.TargetId);
    }

    [Test]
    public async Task Reset_on_active_world_client_reset_clears_outbound_tracker()
    {
        SpawnMonster(MobId);
        SelectAndLatch(MobId);
        await _session.SendAttackRequest(MobId, forced: false);

        typeof(NetSession).GetMethod("ResetActiveWorldClientState", Priv)?.Invoke(_session, null);

        SelectAndLatch(MobId);
        DispatchRefused(MobId, forced: 0, attackActive: 0);

        Assert.IsTrue(_targets.IsAttackTargetSet(), "refusal after reset must not clear without a new outbound attack");
    }

    [Test]
    public async Task Mob_then_white_player_refusal_clears_latch_without_touching_selection()
    {
        SpawnMonster(MobId);
        SelectAndLatch(MobId);
        await _session.SendAttackRequest(MobId, forced: false);
        Assert.IsTrue(_targets.IsAttackTargetSet());

        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);
        await _session.SendAttackRequest(WhitePlayerId, forced: false);

        DispatchRefused(MobId, forced: 0, attackActive: 0);
        Assert.IsTrue(_targets.IsAttackTargetSet(), "late mob refusal must not clear white latch");

        DispatchRefused(WhitePlayerId, forced: 0, attackActive: 0);
        Assert.IsFalse(_targets.IsAttackTargetSet());
        Assert.AreEqual(WhitePlayerId, _local.TargetId);
    }

    void DispatchRefused(int targetObjectId, byte forced, byte attackActive)
    {
        byte[] payload = NetCodec.EncodeAttackRefused(new AttackRefusedNetMsg
        {
            TargetObjectId = targetObjectId,
            Forced = forced,
            AttackActive = attackActive
        });
        ZoneApplyPacket packet = NetZonePacketDecoder.Decode(new PacketEnvelope
        {
            Opcode = NetOpcode.AttackRefused,
            Payload = payload
        });

        var dispatch = (NetZoneDispatch)typeof(NetSession).GetField("_zoneDispatch", Priv).GetValue(_session);
        Assert.IsNotNull(dispatch);
        dispatch.Handle(packet);
    }

    void SelectAndLatch(int objectId)
    {
        Entity entity = _registry.GetOrNull(objectId);
        Assert.IsNotNull(entity);
        _targets.SetTarget(new ObjectData(entity.gameObject), "#ffffff");
        _targets.SetAttackTarget();
        _local.TargetId = objectId;
    }

    GameObject SpawnMonster(int objectId)
    {
        var go = NewObject("Mob_" + objectId);
        var monster = go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId };
        _registry.TryRegisterUser(objectId, monster);
        return go;
    }

    GameObject SpawnWhitePlayer(int objectId)
    {
        var go = NewObject("White_" + objectId);
        var player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = objectId };
        _registry.TryRegisterUser(objectId, go.GetComponent<Entity>());
        return go;
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    static void SetField(object instance, string fieldName, object value)
    {
        FieldInfo field = instance.GetType().GetField(fieldName, Priv);
        Assert.IsNotNull(field, fieldName);
        field.SetValue(instance, value);
    }
}