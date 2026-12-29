using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #2990: clear click attack latch on silent NeedsForce refusal after unforced AttackRequest (CL-2 follow-up).</summary>
public sealed class AttackRequestLatch2990EditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
    const int LocalId = 1;
    const int MobId = 42_001;
    const int WhitePlayerId = 42_002;
    const int OtherPlayerId = 42_003;

    readonly List<GameObject> _objects = new List<GameObject>();
    TcpListener _listener;
    TcpClient _client;
    TcpClient _server;
    NetworkStream _serverStream;
    NetTransport _netTransport;
    NetSession _session;
    NetSession _previousSession;
    TargetManager _targets;
    TargetManager _previousTargets;
    World _world;
    WorldEntityRegistry<Entity> _registry;
    PlayerEntity _local;
    PlayerWorldApply _playerWorldApply;

    [SetUp]
    public void SetUp()
    {
        AttackRequestLatchGate.Reset();

        _previousSession = NetworkingPacketServices.BoundSession;
        _previousTargets = ControllerPacketServices.Targets;
        ConnectionHealth.ResetForTests();

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _client = new TcpClient();
        _client.Connect((IPEndPoint)_listener.LocalEndpoint);
        _server = _listener.AcceptTcpClient();
        _serverStream = _server.GetStream();

        _netTransport = new NetTransport(_ => { });
        SetField(_netTransport, "_client", _client);
        SetField(_netTransport, "_stream", _client.GetStream());
        ((NetOutboundSendPump)typeof(NetTransport).GetField("_outbound", Priv).GetValue(_netTransport))
            .Attach(_client.GetStream());

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv)?.Invoke(_session, null);
        SetField(_session, "_zone", _netTransport);
        typeof(NetSession).GetProperty("SessionObjectId", BindingFlags.Instance | BindingFlags.Public)
            ?.SetValue(_session, LocalId);
        NetworkingPacketServices.Bind(session: _session);

        _registry = new WorldEntityRegistry<Entity>();
        _world = NewObject("LatchWorld").AddComponent<World>();
        typeof(World).GetField("_entities", Priv).SetValue(_world, _registry);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: _world);
        ControllerPacketServices.Bind(gameWorld: _world);

        _targets = NewObject("LatchTargets").AddComponent<TargetManager>();
        SetField(_targets, "_spawned", new SpawnedEntityCatalog(_registry));
        ControllerPacketServices.Bind(targets: _targets);
        TargetPacketServices.Bind(_targets);
        ActionPacketServices.Bind(targets: _targets);

        var localGo = NewObject("LocalHero");
        _local = localGo.AddComponent<PlayerEntity>();
        _local.Identity = new EntityIdentity { Id = LocalId };
        DomainPacketServices.Bind(localPlayer: _local);

        _playerWorldApply = new PlayerWorldApply(EntityActionPacketServices.Actions);
        ZoneCommands.Bind(new FineageZoneTransport());
    }

    [TearDown]
    public void TearDown()
    {
        CastLease.Clear();
        AttackRequestLatchGate.Reset();
        ZoneCommands.Unbind();
        NetworkingPacketServices.Bind(session: _previousSession);
        ControllerPacketServices.Bind(targets: _previousTargets);

        _netTransport?.Dispose();
        _server?.Close();
        _listener?.Stop();

        foreach (GameObject go in _objects)
        {
            if (go != null)
                Object.DestroyImmediate(go);
        }
        _objects.Clear();
    }

    [Test]
    public async Task Plain_unforced_on_white_party_target_clears_latch_through_real_send()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);

        await _session.SendAttackRequest(WhitePlayerId, forced: false);

        Assert.IsFalse(_targets.IsAttackTargetSet());
        Assert.AreEqual(WhitePlayerId, _local.TargetId);
    }

    [Test]
    public async Task Accepted_attack_keeps_latch_via_inbound_attack_state()
    {
        SpawnMonster(MobId);
        SelectAndLatch(MobId);

        await _session.SendAttackRequest(MobId, forced: false);
        Assert.IsTrue(_targets.IsAttackTargetSet());

        var swing = new AttackStateMsg
        {
            AttackerValue = (uint)LocalId,
            TargetValue = (uint)MobId,
            Damage = 10
        };
        _session.ApplyAttackState(swing);
        PumpAttackToLocal(swing);

        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    [Test]
    public async Task Ctrl_auto_attack_running_plain_unforced_refuse_keeps_latch()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SelectAndLatch(WhitePlayerId);
        _local.TargetId = WhitePlayerId;
        _local.isAutoAttack = true;

        await _session.SendAttackRequest(WhitePlayerId, forced: true);
        await _session.SendAttackRequest(WhitePlayerId, forced: false);

        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    [Test]
    public async Task Accepted_attack_then_spell_reject_keeps_latch()
    {
        SpawnMonster(MobId);
        SelectAndLatch(MobId);
        await _session.SendAttackRequest(MobId, forced: false);

        var swing = new AttackStateMsg
        {
            AttackerValue = (uint)LocalId,
            TargetValue = (uint)MobId,
            Damage = 5
        };
        _session.ApplyAttackState(swing);
        PumpAttackToLocal(swing);
        Assert.IsTrue(_targets.IsAttackTargetSet());

        SkillActivationGate.OnReject("skill_mp");
        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    [Test]
    public async Task Click_A_then_B_late_silent_refusal_for_A_leaves_B_latched()
    {
        SpawnWhitePlayer(WhitePlayerId);
        SpawnMonster(OtherPlayerId);
        SelectAndLatch(WhitePlayerId);
        await _session.SendAttackRequest(WhitePlayerId, forced: false);
        Assert.IsFalse(_targets.IsAttackTargetSet());

        SelectAndLatch(OtherPlayerId);
        await _session.SendAttackRequest(OtherPlayerId, forced: false);
        Assert.IsTrue(_targets.IsAttackTargetSet(), "B should stay latched while its swing is still pending");

        Assert.IsTrue(AttackRequestLatchGate.TryConsumeSilentRefusal(), "late ActionFailed for A");
        Assert.IsTrue(_targets.IsAttackTargetSet(), "late ActionFailed for A must not clear B");
        Assert.AreEqual(OtherPlayerId, _targets.Target.Identity.Id);
    }

    [Test]
    public async Task Unforced_attack_queued_during_cast_keeps_latch()
    {
        SpawnMonster(MobId);
        SelectAndLatch(MobId);
        CastLease.Begin(LocalId, 60_000);
        Assert.IsTrue(MagicSkillPresentation.IsLocalCastLocked);

        await _session.SendAttackRequest(MobId, forced: false);

        Assert.IsTrue(_targets.IsAttackTargetSet());
        Assert.IsTrue(AttackRequestLatchGate.PendingCount > 0);
    }

    void SelectAndLatch(int targetId)
    {
        Entity entity = _world.GetEntityNoLockSync(targetId);
        _targets.SetTarget(new ObjectData(entity.gameObject), "#ffffff");
        _targets.SetAttackTarget();
        _local.TargetId = targetId;
        Assert.IsTrue(_targets.IsAttackTargetSet());
    }

    void PumpAttackToLocal(AttackStateMsg swing)
    {
        var dto = new AttackDto();
        dto.InitFromNet(
            (int)swing.AttackerValue,
            (int)swing.TargetValue,
            swing.Damage,
            swing.Flags,
            swing.AttackerX,
            swing.AttackerY,
            swing.AttackerZ,
            swing.TargetX,
            swing.TargetY,
            swing.TargetZ);
        Entity attacker = _world.GetEntityNoLockSync((int)swing.AttackerValue);
        Entity target = _world.GetEntityNoLockSync((int)swing.TargetValue);
        _playerWorldApply.OnAttack(attacker, target, dto);
    }

    GameObject SpawnMonster(int objectId)
    {
        var go = NewObject("Mob_" + objectId);
        var monster = go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId };
        _registry.RegisterNpc(objectId, go.GetComponent<Entity>());
        return go;
    }

    GameObject SpawnWhitePlayer(int objectId)
    {
        var go = NewObject("White_" + objectId);
        var player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = objectId };
        player.ApplyViewerRelation(0, autoAttackable: false);
        _registry.RegisterPlayer(objectId, go.GetComponent<Entity>());
        return go;
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, Priv);
        Assert.IsNotNull(field, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }
}