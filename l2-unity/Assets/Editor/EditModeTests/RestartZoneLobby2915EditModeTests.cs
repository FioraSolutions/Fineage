using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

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
    static Type GameManagerType => FindType("GameManager");
    static Type NetGameHostType => FindType("NetGameHost");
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
        CharSelectNetworkPhase.Reset();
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
        Assert.AreEqual(1, GetZoneLobbyDroppedWorldPackets(session));
        Assert.AreEqual(0, GetMoveStateApplyCount(session));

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
        Assert.AreEqual(1, GetZoneLobbyDroppedWorldPackets(session));
    }

    [Test]
    public void Character_roster_buffers_before_front_end_ready_then_flushes_once()
    {
        Component session = CreateBareSession();
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        AppFlow.EnsureFrontEndRevealedForAuth();

        CharacterRosterMsg roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Invoke(session, "OnZoneLobbyCharacterRoster", roster);
        Assert.AreSame(roster, GetPrivate(session, "_bufferedZoneLobbyRoster"));

        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsNull(GetPrivate(session, "_bufferedZoneLobbyRoster"));
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyFrontEndReady"));

        NetTransport zone = CreateFakeConnectedTransport();
        SetPrivate(session, "_zone", zone);
        SetPrivate(session, "_zoneLobbyRosterRequestSent", false);

        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
        Invoke(session, "NotifyZoneLobbyFrontEndReady");
        Assert.IsTrue((bool)GetPrivate(session, "_zoneLobbyRosterRequestSent"));
    }

    [Test]
    public void Character_roster_after_front_end_ready_applies_immediately_not_buffered_forever()
    {
        AppFlow.EnsureFrontEndRevealedForAuth();
        Component session = CreateBareSession();
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Invoke(session, "NotifyZoneLobbyFrontEndReady");

        CharacterRosterMsg roster = new CharacterRosterMsg
        {
            Characters = new[] { new CharacterSummaryNet { CharacterId = 9, Name = "Hero", Slot = 0 } }
        };
        Invoke(session, "OnZoneLobbyCharacterRoster", roster);
        Assert.IsNull(GetPrivate(session, "_bufferedZoneLobbyRoster"));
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
    public void Begin_zone_lobby_restart_clears_stale_handoff_connect_in_flight()
    {
        Component session = CreateBareSession();
        SetPrivate(session, "_handoffConnectInFlight", true);
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Assert.IsFalse(HandoffConnectInFlight(session));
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
        Assert.AreEqual(0, SessionObjectId(session));
        Assert.IsFalse(ZoneLobbyActive(session));

        Invoke(session, "TickConnectionHealth");
        Assert.IsFalse(monitor.HasUnansweredPing, "hello-only zone without lobby or session id must not Ping");
        Assert.AreEqual(0, ReadOutboundPumpQueueCount(zone));

        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Invoke(session, "TickConnectionHealth");
        Assert.IsTrue(monitor.HasUnansweredPing, "zone lobby must drive Ping without SessionObjectId");
        Assert.Greater(
            ReadOutboundStreamLength(zone),
            0,
            "Ping must be sent on the zone transport (outbound pump may drain the queue immediately)");
    }

    [Test]
    public void OnGameLaunched_with_zone_lobby_invokes_OnAuthAllowed_and_notify_front_end()
    {
        var lobby = new RecordingLobbySession();
        var transport = new RecordingZoneTransport { IsZoneLobbyActive = true };
        var go = new GameObject("Restart2915-GameManager");
        try
        {
            Component manager = go.AddComponent(GameManagerType);
            SetPrivate(manager, "_lobbyFlow", lobby);
            SetPrivate(manager, "_zoneTransport", transport);
            GameManagerType.GetMethod("OnGameLaunched", InstanceAny).Invoke(manager, null);
            Assert.AreEqual(1, lobby.OnAuthAllowedCalls);
            Assert.AreEqual(1, transport.NotifyFrontEndReadyCalls);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Reset_active_world_state_clear_target_does_not_send_target_cancel_packet()
    {
        object previousTransport = ZoneCommandsTransport();
        FieldInfo targetsField = FindType("ControllerPacketServices").GetField("_targets", StaticAny);
        object previousTargets = targetsField.GetValue(null);
        FieldInfo localPlayerField = FindType("DomainPacketServices").GetField("_localPlayer", StaticAny);
        object previousLocalPlayer = localPlayerField.GetValue(null);
        var fake = new FakeZoneTransportFor2915();
        var targetGo = new GameObject("TargetManager-2915");
        var playerGo = new GameObject("PlayerEntity-2915");
        var targetEntityGo = new GameObject("TargetEntity-2915");
        try
        {
            BindZone(fake);
            Component targets = targetGo.AddComponent(FindType("TargetManager"));
            ControllerPacketServicesBind(targets);
            Type entityType = FindType("Entity");
            Type playerEntityType = FindType("PlayerEntity");
            Type identityType = FindType("EntityIdentity");
            Type objectDataType = FindType("ObjectData");

            Component player = playerGo.AddComponent(playerEntityType);
            localPlayerField.SetValue(null, player);

            Component targetEntity = targetEntityGo.AddComponent(entityType);
            object identity = Activator.CreateInstance(identityType);
            identityType.GetProperty("Id", InstanceAny).SetValue(identity, 3);
            entityType.GetProperty("Identity", InstanceAny).SetValue(targetEntity, identity);

            ConstructorInfo objectDataCtor = objectDataType.GetConstructor(InstanceAny, null, new[] { typeof(GameObject) }, null);
            Assert.IsNotNull(objectDataCtor, "ObjectData(GameObject) constructor");
            object objectData = objectDataCtor.Invoke(new object[] { targetEntityGo });

            MethodInfo setTarget = targets.GetType().GetMethod("SetTarget", InstanceAny);
            Assert.IsNotNull(setTarget, "TargetManager.SetTarget");
            setTarget.Invoke(targets, new object[] { objectData, "#FFFFFF" });

            MethodInfo hasTarget = targets.GetType().GetMethod("HasTarget", InstanceAny);
            Assert.IsNotNull(hasTarget, "TargetManager.HasTarget");
            Assert.IsTrue((bool)hasTarget.Invoke(targets, null), "precondition: selection active so ClearTarget would send");
            Assert.AreEqual(3, (int)entityType.GetProperty("TargetId", InstanceAny).GetValue(player), "precondition: local player targets entity");

            Component session = CreateBareSession();
            MethodInfo resetWorld = SessionType.GetMethod("ResetActiveWorldClientState", InstanceAny);
            Assert.IsNotNull(resetWorld, "NetSession.ResetActiveWorldClientState");
            resetWorld.Invoke(session, null);

            Assert.IsFalse(fake.Sent.Exists(name => name.Contains("RequestTargetCancel")));
            Assert.IsFalse((bool)hasTarget.Invoke(targets, null), "selection cleared after reset");
            Assert.AreEqual(-1, (int)entityType.GetProperty("TargetId", InstanceAny).GetValue(player));
        }
        finally
        {
            BindZone(previousTransport);
            targetsField.SetValue(null, previousTargets);
            localPlayerField.SetValue(null, previousLocalPlayer);
            UnityEngine.Object.DestroyImmediate(targetGo);
            UnityEngine.Object.DestroyImmediate(playerGo);
            UnityEngine.Object.DestroyImmediate(targetEntityGo);
        }
    }

    [Test]
    public void Zone_lobby_reject_shows_char_select_lobby_status()
    {
        Type charSelectType = FindType("CharSelectWindow");
        var charSelectGo = new GameObject("CharSelectSpy");
        Component charSelect = charSelectGo.AddComponent(charSelectType);
        var statusLabel = new Label();
        SetPrivate(charSelect, "_lobbyStatus", statusLabel);
        SetCharSelectInstance(charSelect);

        try
        {
            Component session = CreateBareSession();
            object dispatch = CreateDispatch(session);
            Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");

            RejectMsg reject = new RejectMsg { Code = "select_denied", Message = "Cannot enter now." };
            Invoke(
                dispatch,
                "Handle",
                new ZoneApplyPacket
                {
                    Opcode = NetOpcode.Reject,
                    Body = reject,
                    Envelope = new PacketEnvelope
                    {
                        Opcode = NetOpcode.Reject,
                        Payload = NetCodec.EncodeReject(reject)
                    }
                });
            StringAssert.Contains("Cannot enter now.", statusLabel.text);
        }
        finally
        {
            SetCharSelectInstance(null);
            UnityEngine.Object.DestroyImmediate(charSelectGo);
        }
    }

    [UnityTest]
    public IEnumerator Handoff_connect_failure_calls_enter_world_failed_and_relogin()
    {
        var gameManager = new RecordingGameManager();
        NetGameHostBind(gameManager);
        NetZoneHostAllowlist previousAllowlist = FineageWireConfig.ZoneHostAllowlist;
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.CreateLocalAllowlist();
        CharSelectNetworkPhase.Reset();

        try
        {
            Component session = CreateBareSession();
            Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
            AppFlow.BeginWorldEntryAttempt();
            Task task = StartEnterZoneWithHandoffExpectConnectError(session);
            yield return WaitForTaskOnMainThread(session, task, 10f, "EnterZoneWithHandoff");

            Assert.AreEqual(CharSelectNetworkPhaseResult.Failed, CharSelectNetworkPhase.Result);
            Assert.That(CharSelectNetworkPhase.FailureMessage, Is.Not.Null.And.Not.Empty);
            Assert.AreEqual(1, gameManager.OnReloginCalls);
            Assert.IsFalse(HandoffReturnToLoginFlag(session));
        }
        finally
        {
            FineageWireConfig.ZoneHostAllowlist = previousAllowlist;
            NetGameHostUnbind(gameManager);
            CharSelectNetworkPhase.Reset();
        }
    }

    [UnityTest]
    public IEnumerator Handoff_connect_failure_from_stale_attempt_does_not_relogin()
    {
        var gameManager = new RecordingGameManager();
        NetGameHostBind(gameManager);
        NetZoneHostAllowlist previousAllowlist = FineageWireConfig.ZoneHostAllowlist;
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.CreateLocalAllowlist();

        try
        {
            AppFlow.BeginWorldEntryAttempt();
            Component session = CreateBareSession();
            Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
            Task task = StartEnterZoneWithHandoffExpectConnectError(session);
            yield return null;
            DrainSessionMainThread(session);
            Assert.IsTrue(HandoffReturnToLoginFlag(session), "handoff connect must arm return-to-login before attempt is superseded");
            AppFlow.BeginWorldEntryAttempt();
            yield return WaitForTaskOnMainThread(session, task, 10f, "stale EnterZoneWithHandoff");

            Assert.AreEqual(0, gameManager.OnReloginCalls);
            Assert.AreEqual(CharSelectNetworkPhaseResult.InProgress, CharSelectNetworkPhase.Result);
            Assert.IsTrue(HandoffReturnToLoginFlag(session), "stale failure must not consume return-to-login flag");
        }
        finally
        {
            FineageWireConfig.ZoneHostAllowlist = previousAllowlist;
            NetGameHostUnbind(gameManager);
            CharSelectNetworkPhase.Reset();
        }
    }

    [Test]
    public void Zone_auth_refused_after_restart_disconnects_and_relogins()
    {
        var gameManager = new RecordingGameManager();
        NetGameHostBind(gameManager);
        try
        {
            Component session = CreateBareSession();
            NetTransport zone = CreateFakeConnectedTransport();
            SetPrivate(session, "_zone", zone);
            SetPrivate(session, "_returnToLoginOnHandoffFailure", true);
            object dispatch = CreateDispatch(session);

            DispatchZoneAuthResult(dispatch, ok: false, message: "token expired");

            Assert.IsNull(GetPrivate(session, "_zone"), "DisconnectSession must tear down zone transport");
            Assert.AreEqual(1, gameManager.OnReloginCalls);
            Assert.AreEqual(CharSelectNetworkPhaseResult.Failed, CharSelectNetworkPhase.Result);
            Assert.IsFalse(HandoffReturnToLoginFlag(session));
        }
        finally
        {
            NetGameHostUnbind(gameManager);
            CharSelectNetworkPhase.Reset();
        }
    }

    [Test]
    public void Zone_auth_refused_on_normal_login_does_not_relogin()
    {
        var gameManager = new RecordingGameManager();
        NetGameHostBind(gameManager);
        try
        {
            Component session = CreateBareSession();
            NetTransport zone = CreateFakeConnectedTransport();
            SetPrivate(session, "_zone", zone);
            SetPrivate(session, "_returnToLoginOnHandoffFailure", false);
            object dispatch = CreateDispatch(session);

            DispatchZoneAuthResult(dispatch, ok: false, message: "bad token");

            Assert.AreSame(zone, GetPrivate(session, "_zone"), "normal refuse must not disconnect session");
            Assert.AreEqual(0, gameManager.OnReloginCalls);
            Assert.AreEqual(CharSelectNetworkPhaseResult.Failed, CharSelectNetworkPhase.Result);
        }
        finally
        {
            NetGameHostUnbind(gameManager);
            CharSelectNetworkPhase.Reset();
        }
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

    static int GetZoneLobbyDroppedWorldPackets(Component session) =>
        (int)GetProp(session, "ZoneLobbyDroppedWorldPackets");

    static int GetMoveStateApplyCount(Component session) =>
        (int)GetProp(session, "MoveStateApplyCountForTests");

    static void DrainSessionMainThread(Component session)
    {
        object mainThread = GetPrivate(session, "_mainThread");
        MethodInfo drain = mainThread.GetType().GetMethod("DrainFrame", InstanceAny);
        Assert.IsNotNull(drain);
        for (int i = 0; i < 8; i++)
            drain.Invoke(mainThread, null);
    }

    static IEnumerator WaitForTaskOnMainThread(Component session, Task task, float timeoutSeconds, string label)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSeconds;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
        {
            DrainSessionMainThread(session);
            yield return null;
        }

        Assert.IsTrue(task.IsCompleted, label + " must finish within " + timeoutSeconds + "s without blocking the main thread");
        DrainSessionMainThread(session);
    }

    static Task StartEnterZoneWithHandoffExpectConnectError(Component session)
    {
        object lobbyFlow = GetPrivate(session, "_lobbyFlow");
        var handoff = new HandoffMsg
        {
            CharacterId = 1,
            Account = "acct",
            Token = "tok",
            ZoneHost = "127.0.0.1",
            ZonePort = 1
        };
        MethodInfo enter = lobbyFlow.GetType().GetMethod("EnterZoneWithHandoff", InstanceAny);
        Assert.IsNotNull(enter);
        LogAssert.Expect(LogType.Error, new Regex(@"\[Net\] EnterZone failed: .+"));
        return (Task)enter.Invoke(lobbyFlow, new object[] { handoff });
    }

    static bool HandoffReturnToLoginFlag(Component session) =>
        (bool)GetPrivate(session, "_returnToLoginOnHandoffFailure");

    static void DispatchZoneAuthResult(object dispatch, bool ok, string message)
    {
        var result = new ZoneAuthResultMsg { Ok = ok, Code = "denied", Message = message };
        Invoke(
            dispatch,
            "Handle",
            new ZoneApplyPacket { Opcode = NetOpcode.ZoneAuthResult, Body = result });
    }

    static object ZoneCommandsTransport()
    {
        Type zoneCommands = FindType("ZoneCommands");
        return zoneCommands.GetProperty("Transport", StaticAny).GetValue(null);
    }

    static void BindZone(object transport)
    {
        FindType("ZoneCommands").GetMethod("Bind", StaticAny).Invoke(null, new[] { transport });
    }

    static void ControllerPacketServicesBind(Component targets)
    {
        MethodInfo bind = FindType("ControllerPacketServices").GetMethod("Bind", StaticAny);
        ParameterInfo[] parameters = bind.GetParameters();
        object[] args = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].Name == "targets")
                args[i] = targets;
        }

        bind.Invoke(null, args);
    }

    static void SetCharSelectInstance(Component instance)
    {
        FieldInfo field = FindType("CharSelectWindow").GetField("_instance", StaticAny);
        field.SetValue(null, instance);
    }

    static void NetGameHostBind(IGameManager manager) =>
        NetGameHostType.GetMethod("Bind", StaticAny).Invoke(null, new object[] { manager });

    static object NetGameHostTryGet() =>
        NetGameHostType.GetMethod("TryGet", StaticAny).Invoke(null, null);

    static void NetGameHostUnbind(IGameManager manager) =>
        NetGameHostType.GetMethod("Unbind", StaticAny).Invoke(null, new object[] { manager });

    static void InvokeSelectCharacter(Component session, int characterId, string name, int slot)
    {
        MethodInfo method = SessionType.GetMethod("SelectCharacter", InstanceAny);
        Assert.IsNotNull(method, "SelectCharacter");
        var task = (Task)method.Invoke(session, new object[] { characterId, name, slot });
        // Only safe when SelectCharacter returns before awaiting (e.g. handoff connect in flight).
        Assert.IsTrue(task.IsCompleted, "SelectCharacter must not be blocked synchronously on the Unity main thread");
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
        var stream = new MemoryStream();
        SetPrivate(transport, "_stream", stream);
        object outbound = GetPrivate(transport, "_outbound");
        outbound.GetType()
            .GetMethod("Attach", InstanceAny, null, new[] { typeof(Stream) }, null)
            .Invoke(outbound, new object[] { stream });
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

    static long ReadOutboundStreamLength(NetTransport transport)
    {
        object stream = GetPrivate(transport, "_stream");
        Assert.IsNotNull(stream, "NetTransport._stream");
        if (stream is MemoryStream memory)
            return memory.Length;
        PropertyInfo length = stream.GetType().GetProperty("Length", InstanceAny);
        Assert.IsNotNull(length, stream.GetType().Name + ".Length");
        return (long)length.GetValue(stream);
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

    sealed class RecordingLobbySession : ILobbySession
    {
        public int OnAuthAllowedCalls;

        public void Attach(IGameManager game) { }
        public void LogIn() { }
        public void LogOut() { }
        public void OnLoginServerConnected() { }
        public void OnLoginServerAuthAllowed() { }
        public void OnLoginServerPlayOk() { }
        public void OnConnectingToGameServer() { }
        public void OnReceivedServerList(byte lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers) { }
        public void OnAuthAllowed() => OnAuthAllowedCalls++;
        public void OnCharacterSelect() { }
        public void OnCreateUser(List<PlayerTemplates> playerTemplates) { }
        public void OnCreateUserFail(string text) { }
        public void OnWorldSceneLoaded() { }
        public void OnWorldLoading() { }
        public void OnRelogin() { }
        public void OnDisconnect() { }
        public void OnGameserverSelected() { }
        public void OnStartingGame() { }
        public void OnGameLaunched() { }
        public void CancelPendingStartupTransitions() { }
    }

    sealed class RecordingZoneTransport : IZoneTransport
    {
        public int NotifyFrontEndReadyCalls;
        public bool IsZoneLobbyActive { get; set; }
        public PlayerInfoInterlude PlayerInfo { get; set; }
        public bool TrySendGameCommand(INetworkCommand command) => true;
        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.Connected;
        public int SessionObjectId => 0;
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() => NotifyFrontEndReadyCalls++;
        public void CloseZoneLobbyForRelogin() { }
        public void BeginSession(string account, string password) { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }
        public void Disconnect() { }
        public void ReleaseSessionHost() { }
        public void NotifyDisconnected() { }
        public event Action OnDisconnected { add { } remove { } }
    }

    sealed class FakeZoneTransportFor2915 : IZoneTransport
    {
        public readonly List<string> Sent = new List<string>();
        public PlayerInfoInterlude PlayerInfo { get; set; }
        public bool TrySendGameCommand(INetworkCommand command)
        {
            Sent.Add(command.GetType().Name);
            return true;
        }

        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.InWorld;
        public int SessionObjectId => 1;
        public bool IsZoneLobbyActive => false;
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void BeginSession(string account, string password) { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { }
        public void Disconnect() { }
        public void ReleaseSessionHost() { }
        public void NotifyDisconnected() { }
        public event Action OnDisconnected { add { } remove { } }
    }

    sealed class RecordingGameManager : IGameManager
    {
        public int OnReloginCalls;
        int IGameManager.ProtocolVersion => 0;
        public bool IsSwitchingServer { get; set; }
        public bool WorldSpawnReady { get; set; }
        public GameState GameState { get; set; }
        public void OnLoginServerConnected() { }
        public void OnLoginServerAuthAllowed() { }
        public void OnLoginServerPlayOk() { }
        public void OnConnectingToGameServer() { }
        public void OnReceivedServerList(byte lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers) { }
        public void OnAuthAllowed() { }
        public void OnCharacterSelect() { }
        public void OnCreateUser(List<PlayerTemplates> playerTemplates) { }
        public void OnCreateUserFail(string text) { }
        public void OnWorldSceneLoaded() { }
        public void OnWorldLoading() { }
        public void OnRelogin() => OnReloginCalls++;
        public void OnDisconnect() { }
        public void QuitGame() { }
    }
}