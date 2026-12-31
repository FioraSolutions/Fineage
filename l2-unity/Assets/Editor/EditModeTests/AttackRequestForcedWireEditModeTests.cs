using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>CL-2 (#2758): AttackRequest <c>Forced</c> from Ctrl capture; latch does not force the wire byte.</summary>
public sealed class AttackRequestForcedWireEditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags StaticPriv = BindingFlags.Static | BindingFlags.NonPublic;
    static readonly FieldInfo GameCtrlApplicationFocusedField = typeof(GameCtrl).GetField(
        "ApplicationFocusedForTests",
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    static readonly FieldInfo ShortcutActionsField = typeof(ShortcutPacketServices).GetField(
        "_actions",
        StaticPriv);
    static readonly FieldInfo PlayerActionsInstanceField = typeof(PlayerActions).GetField(
        "_instance",
        StaticPriv);
    const int TargetId = 42_001;
    const int PartyMemberId = 42_002;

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
    IZoneTransport _previousZoneTransport;
    World _world;
    WorldEntityRegistry<Entity> _registry;
    PlayerEntity _previousLocalPlayer;
    PlayerActions _previousShortcutActions;
    PlayerActions _previousPlayerActionsInstance;
    bool? _previousFocusOverride;
    InputSettings.BackgroundBehavior _previousBackgroundBehavior;
    Keyboard _testKeyboard;

    [SetUp]
    public void SetUp()
    {
        _testKeyboard = InputSystem.AddDevice<Keyboard>();
        _previousFocusOverride = GetGameCtrlApplicationFocusedForTests();
        SetGameCtrlApplicationFocusedForTests(true);
        _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;
        _previousShortcutActions = ShortcutActionsField != null
            ? (PlayerActions)ShortcutActionsField.GetValue(null)
            : null;
        _previousPlayerActionsInstance = PlayerActionsInstanceField != null
            ? (PlayerActions)PlayerActionsInstanceField.GetValue(null)
            : null;

        _previousSession = NetworkingPacketServices.BoundSession;
        _previousTargets = ControllerPacketServices.Targets;
        _previousZoneTransport = ZoneCommands.Transport;

        ConnectionHealth.ResetForTests();

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _client = new TcpClient();
        _client.Connect((IPEndPoint)_listener.LocalEndpoint);
        _server = _listener.AcceptTcpClient();
        _serverStream = _server.GetStream();
        _serverStream.ReadTimeout = 5000;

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
            ?.SetValue(_session, 1);
        NetworkingPacketServices.Bind(session: _session);

        _registry = new WorldEntityRegistry<Entity>();

        _targets = NewObject("CL2TargetManager").AddComponent<TargetManager>();
        SetField(_targets, "_spawned", new SpawnedEntityCatalog(_registry));
        ControllerPacketServices.Bind(targets: _targets);
        TargetPacketServices.Bind(_targets);
        ActionPacketServices.Bind(targets: _targets);
        _world = NewObject("CL2World").AddComponent<World>();
        typeof(World).GetField("_entities", Priv).SetValue(_world, _registry);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: _world);
        ControllerPacketServices.Bind(gameWorld: _world);

        ZoneCommands.Bind(new FineageZoneTransport());
    }

    [TearDown]
    public void TearDown()
    {
        SetGameCtrlApplicationFocusedForTests(_previousFocusOverride);
        InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;

        foreach (GameObject go in _objects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _objects.Clear();

        RestorePlayerActionsInstance();
        RestoreShortcutPacketServices();
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        ZoneCommands.Unbind();
        if (_previousZoneTransport != null)
            ZoneCommands.Bind(_previousZoneTransport);
        NetworkingPacketServices.Bind(session: _previousSession);
        ControllerPacketServices.Bind(targets: _previousTargets);

        _netTransport?.Dispose();
        _server?.Close();
        _listener?.Stop();

        if (_testKeyboard != null)
        {
            InputSystem.RemoveDevice(_testKeyboard);
            _testKeyboard = null;
        }
    }

    void PressLeftCtrl()
    {
        Assert.IsNotNull(_testKeyboard);
        InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState(Key.LeftCtrl));
        InputSystem.Update();
    }

    void ReleaseLeftCtrl()
    {
        Assert.IsNotNull(_testKeyboard);
        InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState());
        InputSystem.Update();
    }

    static bool? GetGameCtrlApplicationFocusedForTests() =>
        GameCtrlApplicationFocusedField == null
            ? null
            : (bool?)GameCtrlApplicationFocusedField.GetValue(null);

    static void SetGameCtrlApplicationFocusedForTests(bool? value)
    {
        Assert.IsNotNull(GameCtrlApplicationFocusedField, "GameCtrl.ApplicationFocusedForTests");
        GameCtrlApplicationFocusedField.SetValue(null, value);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, Priv);
        Assert.IsNotNull(field, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    void WireMinimalLocalPlayer()
    {
        var selfGo = NewObject("LocalPlayer");
        var self = selfGo.AddComponent<PlayerEntity>();
        DomainPacketServices.Bind(localPlayer: self);
    }

    void WireLocalPlayerAlreadyOnTarget(int targetId)
    {
        WireMinimalLocalPlayer();
        DomainPacketServices.LocalPlayer.TargetId = targetId;
    }

    void PrepareChatAttackCommandHarness()
    {
        WireMinimalLocalPlayer();
        CreateWiredPlayerActionsForChat();
    }

    PlayerActions CreateWiredPlayerActionsForChat()
    {
        ReleaseLivePlayerActionsSingleton();
        var actions = NewObject("PlayerActions").AddComponent<PlayerActions>();
        SetField(actions, "_targets", _targets);
        EditModeMonoBehaviourLifecycle.InvokeDeclaredAwake(actions);
        BindAttackOnActions(actions);
        return actions;
    }

    void RestoreShortcutPacketServices()
    {
        Assert.IsNotNull(ShortcutActionsField, "ShortcutPacketServices._actions");
        ShortcutActionsField.SetValue(null, _previousShortcutActions);
    }

    static void ReleaseLivePlayerActionsSingleton()
    {
        if (PlayerActionsInstanceField == null)
            return;

        var instance = (PlayerActions)PlayerActionsInstanceField.GetValue(null);
        if (instance != null && (UnityEngine.Object)instance != null)
            UnityEngine.Object.DestroyImmediate(instance.gameObject);

        PlayerActionsInstanceField.SetValue(null, null);
    }

    void RestorePlayerActionsInstance()
    {
        if (PlayerActionsInstanceField == null)
            return;

        var live = (PlayerActions)PlayerActionsInstanceField.GetValue(null);
        if (live != null && (UnityEngine.Object)live != null)
            UnityEngine.Object.DestroyImmediate(live.gameObject);

        PlayerActionsInstanceField.SetValue(null, _previousPlayerActionsInstance);
    }

    GameObject SpawnAttackableMonster(int objectId)
    {
        var go = NewObject("Monster_" + objectId);
        var monster = go.AddComponent<MonsterEntity>();
        monster.Identity = new EntityIdentity { Id = objectId };
        Entity entity = go.GetComponent<Entity>();
        _registry.TryRegisterUser(objectId, entity);
        return go;
    }

    byte[] ReadExactly(int count)
    {
        var buf = new byte[count];
        int read = 0;
        while (read < count)
        {
            int n = _serverStream.Read(buf, read, count - read);
            Assert.Greater(n, 0, "zone socket closed while reading a frame");
            read += n;
        }
        return buf;
    }

    byte[] ReadPayload(ushort opcode)
    {
        for (int i = 0; i < 32; i++)
        {
            int total = BitConverter.ToInt32(ReadExactly(4), 0);
            byte[] body = ReadExactly(total);
            ushort op = BitConverter.ToUInt16(body, 2);
            int payloadLength = BitConverter.ToInt32(body, 10);
            if (op != opcode)
                continue;
            var payload = new byte[payloadLength];
            Array.Copy(body, PacketEnvelope.HeaderSize, payload, 0, payloadLength);
            return payload;
        }
        Assert.Fail("no frame with opcode 0x" + opcode.ToString("X4"));
        return null;
    }

    AttackRequestNetMsg ReadAttackRequest()
    {
        return NetCodec.DecodeAttackRequest(ReadPayload(NetOpcode.AttackRequest));
    }

    static void AssertForcedTail(AttackRequestNetMsg atk, byte expected)
    {
        byte[] wire = NetCodec.EncodeAttackRequest(new AttackRequestNetMsg
        {
            TargetObjectId = atk.TargetObjectId,
            Forced = atk.Forced ?? false
        });
        Assert.AreEqual(5, wire.Length);
        Assert.AreEqual(expected, wire[4]);
    }

    void SendRepeatClickThroughClickManager(bool holdCtrl)
    {
        GameObject monster = SpawnAttackableMonster(TargetId);
        WireLocalPlayerAlreadyOnTarget(TargetId);
        _targets.SetTarget(new ObjectData(monster), "#ffffff");
        _targets.SetAttackTarget();

        if (holdCtrl)
            PressLeftCtrl();

        var click = NewObject("ClickManager").AddComponent<ClickManager>();
        SetField(click, "_targetObjectData", new ObjectData(monster));
        click.OnClickOnEntity();
    }

    [Test]
    public void Repeat_click_with_attack_latch_sends_forced_zero_through_real_transport()
    {
        SendRepeatClickThroughClickManager(holdCtrl: false);
        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsFalse(atk.Forced ?? true);
        AssertForcedTail(atk, 0);
    }

    [Test]
    public void Ctrl_click_sends_forced_one_through_real_transport()
    {
        SendRepeatClickThroughClickManager(holdCtrl: true);
        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsTrue(atk.Forced ?? false);
        AssertForcedTail(atk, 1);
    }

    [Test]
    public void Stored_forceAttackWire_survives_ctrl_release_before_transport_send()
    {
        SpawnAttackableMonster(TargetId);
        WireLocalPlayerAlreadyOnTarget(TargetId);

        PressLeftCtrl();
        bool forcedAtClick = GameCtrl.IsHeld;
        ReleaseLeftCtrl();
        Assert.IsFalse(GameCtrl.IsHeld);

        var cmd = new ClickActionCommand(TargetId, 0, 0, 0, 0, forceAttackWire: forcedAtClick);
        Assert.IsTrue(new FineageZoneTransport().TrySendGameCommand(cmd));

        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsTrue(atk.Forced ?? false);
        AssertForcedTail(atk, 1);
    }

    [Test]
    public void Chat_attack_command_sends_forced_zero_even_when_ctrl_held()
    {
        GameObject monster = SpawnAttackableMonster(TargetId);
        PrepareChatAttackCommandHarness();
        _targets.SetTarget(new ObjectData(monster), "#ffffff");

        PressLeftCtrl();
        InvokeExecuteAttack(force: false);

        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsFalse(atk.Forced ?? true);
        AssertForcedTail(atk, 0);
    }

    [Test]
    public void Chat_attackforce_command_sends_forced_one_without_ctrl()
    {
        GameObject monster = SpawnAttackableMonster(TargetId);
        PrepareChatAttackCommandHarness();
        _targets.SetTarget(new ObjectData(monster), "#ffffff");

        InvokeExecuteAttack(force: true);

        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsTrue(atk.Forced ?? false);
        AssertForcedTail(atk, 1);
    }

    [Test]
    public void Party_assist_style_select_sends_forced_zero_on_wire()
    {
        WireMinimalLocalPlayer();
        GameObject memberGo = NewObject("PartyMember");
        var member = memberGo.AddComponent<PlayerEntity>();
        member.Identity = new EntityIdentity { Id = PartyMemberId };
        member.TargetId = TargetId;
        _registry.TryRegisterUser(PartyMemberId, memberGo.GetComponent<Entity>());

        SpawnAttackableMonster(TargetId);
        Assert.IsTrue(PartyTargetAssistServices.TrySelectPartyMember(PartyMemberId));

        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsFalse(atk.Forced ?? true);
        AssertForcedTail(atk, 0);
    }

    [Test]
    public void Focus_loss_sequence_after_ctrl_does_not_force_next_click()
    {
        GameObject monster = SpawnAttackableMonster(TargetId);
        WireLocalPlayerAlreadyOnTarget(TargetId);

        PressLeftCtrl();
        SetGameCtrlApplicationFocusedForTests(false);
        ReleaseLeftCtrl();
        Assert.IsFalse(GameCtrl.IsHeld);

        SetGameCtrlApplicationFocusedForTests(true);

        var click = NewObject("ClickManagerAfterFocus").AddComponent<ClickManager>();
        SetField(click, "_targetObjectData", new ObjectData(monster));
        click.OnClickOnEntity();

        AttackRequestNetMsg atk = ReadAttackRequest();
        Assert.IsFalse(atk.Forced ?? true);
        AssertForcedTail(atk, 0);
    }

    [Test]
    public void Reports_background_behavior_for_pr_documentation()
    {
        Debug.Log("CL-2 InputSystem.settings.backgroundBehavior=" + InputSystem.settings.backgroundBehavior);
    }

    [Test]
    public void Outbound_attack_intent_does_not_set_local_IsAttack_before_server_swing()
    {
        var playerGo = NewObject("LocalPlayerNoPredict");
        var player = playerGo.AddComponent<PlayerEntity>();
        DomainPacketServices.Bind(localPlayer: player);
        player.IsAttack = false;

        var attack = new AttackAction();
        GameObject monster = SpawnAttackableMonster(TargetId);
        attack.Bind(_targets);
        _targets.SetTarget(new ObjectData(monster), "#ffffff");

        attack.UseAction(wireForceAttack: false);
        Assert.IsFalse(player.IsAttack);
    }

    void BindAttackOnActions(PlayerActions actions)
    {
        var dict = GetField(actions, "_actions") as Dictionary<ActionType, L2Action>;
        Assert.IsNotNull(dict);
        Assert.IsTrue(dict.TryGetValue(ActionType.Attack, out L2Action action));
        ((AttackAction)action).Bind(_targets);
    }

    static object GetField(object instance, string fieldName)
    {
        FieldInfo field = instance.GetType().GetField(fieldName, Priv);
        Assert.IsNotNull(field, fieldName);
        return field.GetValue(instance);
    }

    static void InvokeExecuteAttack(bool force)
    {
        MethodInfo method = typeof(ChatWindow).GetMethod("ExecuteAttack", StaticPriv);
        Assert.IsNotNull(method, "ChatWindow.ExecuteAttack");
        method.Invoke(null, new object[] { force });
    }
}