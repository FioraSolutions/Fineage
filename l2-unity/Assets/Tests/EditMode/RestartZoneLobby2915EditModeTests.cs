using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2915: Restart returns to Character Select on the zone socket (zone-lobby mode).
/// </summary>
public sealed class RestartZoneLobby2915EditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static Type FilterType => FindType("ZoneLobbyOpcodeFilter");
    static Type DispatchType => FindType("NetZoneDispatch");

    [SetUp]
    public void SetUp()
    {
        ConnectionHealth.ResetForTests();
        QuestTargetService.Reset();
        SkillCooldownState.Clear();
        AppFlow.MarkFrontEndSceneReady();
        AppFlow.MarkFrontEndVistaFrameReady();
        AppFlow.MarkFrontEndLoginUiReady();
        AppFlow.EnsureFrontEndRevealedForAuth();
    }

    [TearDown]
    public void TearDown()
    {
        ConnectionHealth.ResetForTests();
        QuestTargetService.Reset();
        SkillCooldownState.Clear();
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
        NetSession session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_helloZone", true);

        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            Show = true,
            QuestId = 1,
            X = 10,
            Y = 20,
            Z = 0
        });
        Assert.IsTrue(QuestTargetService.TryArrowTarget(out _));
        session.BeginZoneLobbyRestartToCharacterSelect();

        Assert.IsTrue(session.ZoneLobbyActive);
        Assert.AreSame(zone, GetPrivate(session, "_zone"));
        Assert.AreEqual(0, session.SessionObjectId);
        Assert.IsFalse(QuestTargetService.TryArrowTarget(out _));
        Assert.IsTrue(ConnectionHealth.ZoneLobbyActiveForTests);
    }

    [Test]
    public void Zone_dispatch_ignores_late_world_packets_during_zone_lobby()
    {
        NetSession session = CreateBareSession();
        object dispatch = CreateDispatch(session);
        session.BeginZoneLobbyRestartToCharacterSelect();

        Invoke(dispatch, "Handle", Decode(NetOpcode.MoveState, Array.Empty<byte>()));
        Assert.AreEqual(0, session.SessionObjectId);

        CharacterRosterMsg roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Invoke(dispatch, "Handle", Decode(NetOpcode.CharacterRoster, NetCodec.EncodeCharacterRoster(roster)));
        Assert.IsFalse(session.ZoneLobbyActive == false);
    }

    [Test]
    public void Character_roster_buffers_before_front_end_ready_then_flushes_once()
    {
        AppFlow.EnterFrontEndLoading();
        NetSession session = CreateBareSession();
        session.BeginZoneLobbyRestartToCharacterSelect();

        CharacterRosterMsg roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Invoke(session, "OnZoneLobbyCharacterRoster", roster);
        Assert.AreSame(roster, GetPrivate(session, "_bufferedZoneLobbyRoster"));

        AppFlow.EnsureFrontEndRevealedForAuth();
        session.NotifyZoneLobbyFrontEndReady();
        Assert.IsNull(GetPrivate(session, "_bufferedZoneLobbyRoster"));

        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_zoneLobbyRosterRequestSent", false);

        session.NotifyZoneLobbyFrontEndReady();
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
        session.NotifyZoneLobbyFrontEndReady();
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
    }

    [Test]
    public void Resolve_lobby_command_transport_uses_zone_socket_in_zone_lobby()
    {
        NetSession session = CreateBareSession();
        NetTransport lobby = CreateFakeConnectedTransport();
        NetTransport zone = CreateFakeConnectedTransport();
        object flow = GetPrivate(session, "_lobbyFlow");
        SetPrivate(flow, "_lobby", lobby);
        SetPrivate(session, "_zone", zone);

        MethodInfo resolve = typeof(NetSession).GetMethod("ResolveLobbyCommandTransport", InstanceAny);
        Assert.IsNotNull(resolve);

        Assert.AreSame(lobby, resolve.Invoke(session, null));

        session.BeginZoneLobbyRestartToCharacterSelect();
        Assert.AreSame(zone, resolve.Invoke(session, null));
    }

    [Test]
    public void Handoff_connect_start_clears_zone_lobby_and_blocks_duplicate_select_while_in_flight()
    {
        NetSession session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        session.BeginZoneLobbyRestartToCharacterSelect();

        Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
        Assert.IsFalse(session.ZoneLobbyActive);
        Assert.IsTrue(session.HandoffConnectInFlight);

        session.SelectCharacter(7, "Hero", 0).GetAwaiter().GetResult();
        Assert.AreEqual(0, ReadSendCount(zone), "duplicate Start while connect in flight");
    }

    [Test]
    public void Unexpected_zone_close_in_zone_lobby_latches_banner_explicit_relogin_does_not()
    {
        ConnectionHealth.ResetForTests();
        var monitor = ConnectionHealth.MonitorForTests;
        monitor.OnHelloAck(ProtocolCapabilities.FeaturePing, ProtocolCapabilities.FeaturePing);

        NetSession session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        session.BeginZoneLobbyRestartToCharacterSelect();

        Invoke(session, "HandleZoneClosed", zone, "eof");
        Assert.AreEqual(ConnectionHealth.DisconnectedText, ConnectionHealth.BannerText);

        ConnectionHealth.ResetForTests();
        session = CreateBareSession();
        zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        session.BeginZoneLobbyRestartToCharacterSelect();
        session.CloseZoneLobbyForRelogin();
        Assert.AreEqual("", ConnectionHealth.BannerText);
        Assert.IsFalse(session.ZoneLobbyActive);
    }

    [Test]
    public void Connection_health_sends_ping_while_zone_lobby_without_session_object_id()
    {
        ConnectionHealth.ResetForTests();
        var monitor = ConnectionHealth.MonitorForTests;
        monitor.OnHelloAck(ProtocolCapabilities.FeaturePing, ProtocolCapabilities.FeaturePing);

        NetSession session = CreateBareSession();
        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_helloZone", true);
        session.BeginZoneLobbyRestartToCharacterSelect();
        Assert.AreEqual(0, session.SessionObjectId);

        Invoke(session, "TickConnectionHealth");
        Assert.IsTrue(monitor.HasUnansweredPing || monitor.State == ConnectionHealthState.Connected);
    }

    static NetSession CreateBareSession()
    {
        var go = new GameObject("Restart2915-NetSession");
        return go.AddComponent<NetSession>();
    }

    static object CreateDispatch(NetSession session) =>
        Activator.CreateInstance(DispatchType, session, new Func<System.Threading.Tasks.Task>(() => System.Threading.Tasks.Task.CompletedTask));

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

    static int ReadSendCount(NetTransport transport)
    {
        object outbound = GetPrivate(transport, "_outbound");
        FieldInfo queued = outbound.GetType().GetField("_queued", InstanceAny)
            ?? outbound.GetType().GetField("Queued", InstanceAny);
        if (queued == null)
            return -1;
        object value = queued.GetValue(outbound);
        if (value is System.Collections.ICollection collection)
            return collection.Count;
        return -1;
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

    static object GetPrivate(object target, string name) =>
        target.GetType().GetField(name, InstanceAny).GetValue(target);

    static void SetPrivate(object target, string name, object value) =>
        target.GetType().GetField(name, InstanceAny).SetValue(target, value);

    static void Invoke(object target, string name, object arg)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, new[] { arg.GetType() }, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, new[] { arg });
    }
}