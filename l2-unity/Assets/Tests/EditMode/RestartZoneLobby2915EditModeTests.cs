using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2915: Restart returns to Character Select on the zone socket (zone-lobby mode).
/// Types in Assembly-CSharp are reached only via reflection (Fineage.EditModeTests has no asmdef ref).
/// </summary>
public sealed class RestartZoneLobby2915EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static Type SessionType => FindType("NetSession");
    static Type FilterType => FindType("ZoneLobbyOpcodeFilter");
    static Type DispatchType => FindType("NetZoneDispatch");
    static Type HealthType => FindType("ConnectionHealth");
    static Type QuestTargetType => FindType("QuestTargetService");
    static Type SkillCooldownType => FindType("SkillCooldownState");

    readonly List<GameObject> _sessionHosts = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        DestroySessionHosts();
        ConnectionHealthResetForTests();
        QuestTargetReset();
        SkillCooldownClear();
        AppFlow.MarkFrontEndSceneReady();
        AppFlow.MarkFrontEndVistaFrameReady();
        AppFlow.MarkFrontEndLoginUiReady();
        AppFlow.EnsureFrontEndRevealedForAuth();
    }

    [TearDown]
    public void TearDown()
    {
        DestroySessionHosts();
        ConnectionHealthResetForTests();
        QuestTargetReset();
        SkillCooldownClear();
    }

    [Test]
    public void Zone_lobby_opcode_filter_blocks_move_state_and_allows_roster()
    {
        MethodInfo isAllowed = FilterType.GetMethod("IsAllowed", StaticAny);
        Assert.IsNotNull(isAllowed);
        Assert.IsFalse((bool)isAllowed.Invoke(null, new object[] { NetOpcode.MoveState }));
        Assert.IsTrue((bool)isAllowed.Invoke(null, new object[] { NetOpcode.CharacterRoster }));
        Assert.IsTrue((bool)isAllowed.Invoke(null, new object[] { NetOpcode.Handoff }));
    }

    [Test]
    public void Begin_zone_lobby_restart_resets_shared_world_state_and_keeps_zone_transport()
    {
        Component session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_helloZone", true);

        QuestTargetApplyRadarControl(new QuestDirectionNetMsg
        {
            Show = true,
            QuestId = 1,
            X = 10,
            Y = 20,
            Z = 0
        });
        Assert.IsTrue(QuestTargetTryArrowTarget());
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

        Assert.IsTrue(ZoneLobbyActive(session));
        Assert.AreSame(zone, GetPrivate(session, "_zone"));
        Assert.AreEqual(0, SessionObjectId(session));
        Assert.IsFalse(QuestTargetTryArrowTarget());
        Assert.IsTrue(ConnectionHealthZoneLobbyActiveForTests());
    }

    [Test]
    public void Zone_dispatch_ignores_late_world_packets_during_zone_lobby()
    {
        Component session = CreateBareSession();
        object dispatch = CreateDispatch(session);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

        Invoke(
            dispatch,
            "Handle",
            new ZoneApplyPacket { Opcode = NetOpcode.MoveState, Body = new MoveStateMsg { EntityValue = 42 } });
        Assert.AreEqual(0, SessionObjectId(session));

        CharacterRosterMsg roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Invoke(
            dispatch,
            "Handle",
            new ZoneApplyPacket
            {
                Opcode = NetOpcode.CharacterRoster,
                Body = roster,
                Envelope = new PacketEnvelope
                {
                    Opcode = NetOpcode.CharacterRoster,
                    Payload = NetCodec.EncodeCharacterRoster(roster)
                }
            });
        Assert.IsTrue(ZoneLobbyActive(session));
    }

    [Test]
    public void Character_roster_buffers_before_front_end_ready_then_flushes_once()
    {
        AppFlow.EnterFrontEndLoading();
        Component session = CreateBareSession();
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

        CharacterRosterMsg roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Invoke(session, "OnZoneLobbyCharacterRoster", roster);
        Assert.AreSame(roster, GetPrivate(session, "_bufferedZoneLobbyRoster"));

        AppFlow.EnsureFrontEndRevealedForAuth();
        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsNull(GetPrivate(session, "_bufferedZoneLobbyRoster"));

        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_zoneLobbyRosterRequestSent", false);

        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
    }

    [Test]
    public void Resolve_lobby_command_transport_uses_zone_socket_in_zone_lobby()
    {
        Component session = CreateBareSession();
        NetTransport lobby = CreateFakeConnectedTransport();
        NetTransport zone = CreateFakeConnectedTransport();
        object flow = GetPrivate(session, "_lobbyFlow");
        SetPrivate(flow, "_lobby", lobby);
        SetPrivate(session, "_zone", zone);

        MethodInfo resolve = SessionType.GetMethod("ResolveLobbyCommandTransport", InstanceAny);
        Assert.IsNotNull(resolve);

        Assert.AreSame(lobby, resolve.Invoke(session, null));

        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Assert.AreSame(zone, resolve.Invoke(session, null));
    }

    [Test]
    public void Handoff_connect_start_clears_zone_lobby_and_blocks_duplicate_select_while_in_flight()
    {
        Component session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

        Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
        Assert.IsFalse(ZoneLobbyActive(session));
        Assert.IsTrue(HandoffConnectInFlight(session));

        InvokeSelectCharacter(session, 7, "Hero", 0);
        Assert.AreEqual(0, ReadOutboundPumpQueueCount(zone), "duplicate Start while connect in flight");
    }

    [Test]
    public void Unexpected_zone_close_in_zone_lobby_latches_banner_explicit_relogin_does_not()
    {
        ConnectionHealthResetForTests();
        ConnectionHealthMonitor monitor = ConnectionHealthMonitorForTests();
        monitor.OnHelloAck(ProtocolCapabilities.FeaturePing, ProtocolCapabilities.FeaturePing);

        Component session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

        Invoke(session, "HandleZoneClosed", zone, "eof");
        Assert.AreEqual(ConnectionHealthDisconnectedText(), ConnectionHealthBannerText());

        ConnectionHealthResetForTests();
        session = CreateBareSession();
        zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Invoke(session, "CloseZoneLobbyForRelogin");
        Assert.AreEqual("", ConnectionHealthBannerText());
        Assert.IsFalse(ZoneLobbyActive(session));
    }

    [Test]
    public void Connection_health_sends_ping_while_zone_lobby_without_session_object_id()
    {
        ConnectionHealthResetForTests();
        ConnectionHealthMonitor monitor = ConnectionHealthMonitorForTests();
        monitor.OnHelloAck(ProtocolCapabilities.FeaturePing, ProtocolCapabilities.FeaturePing);

        Component session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_helloZone", true);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Assert.AreEqual(0, SessionObjectId(session));

        Invoke(session, "TickConnectionHealth");
        Assert.IsTrue(monitor.HasUnansweredPing || monitor.State == ConnectionHealthState.Connected);
    }

    static void ConnectionHealthResetForTests() =>
        HealthType.GetMethod("ResetForTests", StaticAny).Invoke(null, null);

    static bool ConnectionHealthZoneLobbyActiveForTests() =>
        (bool)HealthType.GetProperty("ZoneLobbyActiveForTests", StaticAny).GetValue(null);

    static string ConnectionHealthDisconnectedText() =>
        (string)HealthType.GetField("DisconnectedText", StaticAny).GetValue(null);

    static string ConnectionHealthBannerText() =>
        (string)HealthType.GetProperty("BannerText", StaticAny).GetValue(null);

    static ConnectionHealthMonitor ConnectionHealthMonitorForTests() =>
        (ConnectionHealthMonitor)HealthType.GetProperty("MonitorForTests", StaticAny).GetValue(null);

    static void QuestTargetReset() =>
        QuestTargetType.GetMethod("Reset", StaticAny).Invoke(null, null);

    static void QuestTargetApplyRadarControl(QuestDirectionNetMsg msg)
    {
        MethodInfo method = QuestTargetType.GetMethod("ApplyRadarControl", StaticAny);
        method.Invoke(null, new object[] { msg });
    }

    static bool QuestTargetTryArrowTarget()
    {
        MethodInfo method = QuestTargetType.GetMethod("TryArrowTarget", StaticAny);
        object[] args = { null };
        return (bool)method.Invoke(null, args);
    }

    static void SkillCooldownClear() =>
        SkillCooldownType.GetMethod("Clear", StaticAny).Invoke(null, null);

    void DestroySessionHosts()
    {
        FieldInfo instanceField = SessionType.GetField("_instance", StaticAny);
        object previous = instanceField.GetValue(null);
        if (previous is Component previousSession && previousSession != null)
            UnityEngine.Object.DestroyImmediate(previousSession.gameObject);

        instanceField.SetValue(null, null);

        for (int i = 0; i < _sessionHosts.Count; i++)
        {
            if (_sessionHosts[i] != null)
                UnityEngine.Object.DestroyImmediate(_sessionHosts[i]);
        }

        _sessionHosts.Clear();
    }

    Component CreateBareSession()
    {
        Assert.IsNotNull(SessionType, "NetSession missing from Assembly-CSharp");
        DestroySessionHosts();
        var go = new GameObject("Restart2915-NetSession");
        _sessionHosts.Add(go);
        Component session = go.AddComponent(SessionType);
        // EditMode does not run Awake on AddComponent (see LocalCastStopApproachEditModeTests).
        MethodInfo awake = SessionType.GetMethod("Awake", InstanceAny);
        Assert.IsNotNull(awake, "NetSession.Awake");
        awake.Invoke(session, null);
        Assert.IsNotNull(
            GetPrivate(session, "_lobbyFlow"),
            "NetSession._lobbyFlow must be initialized after Awake");
        return session;
    }

    static object CreateDispatch(Component session) =>
        Activator.CreateInstance(DispatchType, session, new Func<Task>(() => Task.CompletedTask));

    static bool ZoneLobbyActive(Component session) => (bool)GetProp(session, "ZoneLobbyActive");

    static bool HandoffConnectInFlight(Component session) => (bool)GetProp(session, "HandoffConnectInFlight");

    static int SessionObjectId(Component session) => (int)GetProp(session, "SessionObjectId");

    static void InvokeSelectCharacter(Component session, int characterId, string name, int slot)
    {
        MethodInfo method = SessionType.GetMethod("SelectCharacter", InstanceAny);
        Assert.IsNotNull(method, "SelectCharacter");
        var task = (Task)method.Invoke(session, new object[] { characterId, name, slot });
        task.GetAwaiter().GetResult();
    }

    static object Decode(ushort opcode, byte[] payload)
    {
        Type decoder = FindType("NetZonePacketDecoder");
        MethodInfo decode = decoder.GetMethod("Decode", StaticAny);
        var envelope = new PacketEnvelope { Opcode = opcode, Payload = payload };
        return decode.Invoke(null, new object[] { envelope });
    }

    static NetTransport CreateFakeConnectedTransport()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var client = new TcpClient();
        client.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
        listener.Stop();

        var transport = new NetTransport(_ => { }, null);
        SetPrivate(transport, "_client", client);
        SetPrivate(transport, "_stream", new MemoryStream());
        return transport;
    }

    static int ReadOutboundPumpQueueCount(NetTransport transport)
    {
        Assert.IsNotNull(transport, "transport");
        object outbound = GetPrivate(transport, "_outbound");
        Assert.IsNotNull(outbound, "NetTransport._outbound (NetOutboundSendPump)");

        FieldInfo queueField = outbound.GetType().GetField("_queue", InstanceAny);
        Assert.IsNotNull(queueField, "NetOutboundSendPump._queue");
        object queue = queueField.GetValue(outbound);
        Assert.IsNotNull(queue, "NetOutboundSendPump._queue value");

        PropertyInfo countProperty = queue.GetType().GetProperty("Count", InstanceAny);
        Assert.IsNotNull(countProperty, queue.GetType().Name + ".Count");
        return (int)countProperty.GetValue(queue);
    }

    static Type FindType(string name)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(name);
            if (type != null)
                return type;
        }

        Assert.Fail("type not found: " + name);
        return null;
    }

    static object GetProp(object target, string name) =>
        target.GetType().GetProperty(name, InstanceAny).GetValue(target);

    static object GetPrivate(object target, string name) =>
        target.GetType().GetField(name, InstanceAny).GetValue(target);

    static void SetPrivate(object target, string name, object value)
    {
        Assert.IsNotNull(target, "SetPrivate target null for field " + name);
        FieldInfo field = target.GetType().GetField(name, InstanceAny);
        Assert.IsNotNull(field, "field " + name + " missing on " + target.GetType().Name);
        field.SetValue(target, value);
    }

    static void Invoke(object target, string name, object arg)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, new[] { arg.GetType() }, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, new[] { arg });
    }

    static void Invoke(object target, string name)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, Type.EmptyTypes, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, null);
    }

    static void Invoke(object target, string name, object arg0, object arg1)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, new[] { arg0.GetType(), arg1.GetType() }, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, new[] { arg0, arg1 });
    }
}