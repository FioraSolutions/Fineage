using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>#3037 PR3 — live Net Server Select flow from wire codec through roster.</summary>
public sealed class ServerSelectNetLobbyFlowEditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static Type FlowType => FindType("NetLobbyFlow");
    static Type ProbeType => FindType("ZoneHealthProbeService");

    GameObject _stubRoot;
    readonly List<NetTransport> _transportsToDispose = new List<NetTransport>();
    CharacterRosterMsg _lastRoster;
    string _lastConnectHost;
    FlowStubGameManager _gameManager;
    string _savedTlsPins;

    [SetUp]
    public void SetUp()
    {
        _lastRoster = null;
        _lastConnectHost = null;
        _gameManager = new FlowStubGameManager();
        NetGameHost.Bind(_gameManager);
        _stubRoot = new GameObject("ServerSelectFlowStubs");
        var login = _stubRoot.AddComponent<LoginWindow>();
        SetField(login, "_labelError", new Label());
        PinLegacySingleton(login, typeof(LoginWindow));
        var serverWin = _stubRoot.AddComponent<ServerSelectWindow>();
        PrimeServerSelectWindowForNetFlowTests(serverWin);
        PinLegacySingleton(serverWin, typeof(ServerSelectWindow));
        LoginPacketServices.ClearLoginRuntime();
        _savedTlsPins = FineageWireConfig.NetTlsSpkiPins;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _transportsToDispose.Count - 1; i >= 0; i--)
            _transportsToDispose[i]?.Dispose();
        _transportsToDispose.Clear();
        NetGameHost.Unbind(_gameManager);
        if (_stubRoot != null)
            UnityEngine.Object.DestroyImmediate(_stubRoot);
        LoginPacketServices.ClearLoginRuntime();
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.CreateLocalAllowlist();
        FineageWireConfig.NetTlsSpkiPins = _savedTlsPins;
    }

    [Test]
    public void Unknown_servers_auth_server_list_select_and_roster()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        GrantHello(flow, ProtocolCapabilities.FeatureServerSelect);

        Dispatch(flow, NetOpcode.AuthResult, new AuthResultMsg { Ok = true, Account = "acct" });
        Dispatch(flow, NetOpcode.ServerList, BuildServerList(
            new GameServerEntryNet
            {
                ServerId = 1,
                Name = "A",
                Status = "unknown",
                Traffic = "unknown",
                Type = "normal",
                Host = "127.0.0.1",
                Port = 9
            }));
        SetField(flow, "_selectServerSession", GetField<int>(flow, "_flowSessionId"));
        Dispatch(flow, NetOpcode.SelectServerResult, new SelectServerResultMsg { Ok = true, ServerId = 1 });
        var roster = new CharacterRosterMsg { Characters = Array.Empty<CharacterSummaryNet>() };
        Dispatch(flow, NetOpcode.CharacterRoster, roster);

        Assert.IsNotNull(_lastRoster);
        Assert.AreEqual(0, _lastRoster.Characters.Length);
    }

    [Test]
    public void Auto_reselect_on_restart_issues_select_server_without_list_ui()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        SetField(flow, "_chosenServerId", 2);
        SetField(flow, "_flowSessionId", 1);
        AttachLobby(flow, slot);

        MethodInfo auto = FlowType.GetMethod("TryAutoSelectServerAfterRestartAsync", InstanceAny);
        Task task = (Task)auto.Invoke(flow, new object[] { 2 });
        WaitForOutboundBytes(slot[0], minBytes: 1);
        Assert.AreEqual(1, GetField<int>(flow, "_selectServerSession"));
        SetField(flow, "_selectServerInFlight", false);
        task.GetAwaiter().GetResult();

        Assert.AreEqual(2, GetField<int>(flow, "_autoSelectServerId"));
    }

    [Test]
    public void Handoff_zone_connect_uses_handoff_dial_target()
    {
        object flow = CreateFlow(out _);
        var handoff = new HandoffMsg
        {
            ZoneHost = "127.0.0.1",
            ZonePort = 9102,
            CharacterId = 1,
            Account = "acct",
            Token = "tok"
        };
        Task enter = (Task)FlowType.GetMethod("EnterZoneWithHandoff", InstanceAny)
            .Invoke(flow, new object[] { handoff });
        enter.GetAwaiter().GetResult();
        Assert.AreEqual("127.0.0.1", _lastConnectHost);
    }

    [Test]
    public void Late_select_result_after_flow_bump_is_ignored()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        SetField(flow, "_selectServerSession", 1);
        SetField(flow, "_flowSessionId", 2);
        Dispatch(flow, NetOpcode.SelectServerResult, new SelectServerResultMsg { Ok = true, ServerId = 1 });
        Assert.IsNull(_lastRoster);
    }

    [Test]
    public void Probe_hello_wire_carries_no_account_or_token()
    {
        byte[] hello = NetCodec.EncodeHello(new HelloMsg
        {
            ClientName = "unity-zone-health-probe",
            FeatureFlags = ProtocolCapabilities.FeatureZoneHealthProbe | ProtocolCapabilities.FeaturePing
        });
        MethodInfo decode = ProbeType.GetMethod("DecodeProbeHelloForWireGuard", StaticAny);
        HelloMsg decoded = (HelloMsg)decode.Invoke(null, new object[] { hello });
        string text = decoded.ClientName + decoded.FeatureFlags;
        Assert.IsFalse(text.Contains("token", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(text.Contains("account", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(text.Contains("ticket", StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public void Disallowed_probe_host_returns_null_without_connecting()
    {
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.FromHosts(new[] { "allowed.local" });
        object service = Activator.CreateInstance(ProbeType,
            new Action<Action>(a => a()),
            new ZoneHealthProbeService.PingSampleHandler((_, __) => { }));
        MethodInfo measure = ProbeType.GetMethod("MeasurePingAsync", InstanceAny);
        var entry = new GameServerEntryNet { ServerId = 1, Host = "not-allowed.local", Port = 9100 };
        LogAssert.Expect(LogType.Error, "[ZoneHealthProbe] host not allowlisted for serverId=1");
        Task<int?> task = (Task<int?>)measure.Invoke(service, new object[] { entry, default(System.Threading.CancellationToken) });
        Assert.IsNull(task.GetAwaiter().GetResult());
        (service as IDisposable)?.Dispose();
    }

    [Test]
    public void Server_required_reject_retries_list_only_once()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        SetField(flow, "_serverSelectUiVisible", true);
        Dispatch(flow, NetOpcode.Reject, new RejectMsg { Code = "server_required", Message = "pick a server" });
        Assert.IsTrue(GetField<bool>(flow, "_serverRequiredRetried"));
        int sessionAfterFirst = GetField<int>(flow, "_serverListSession");
        Dispatch(flow, NetOpcode.Reject, new RejectMsg { Code = "server_required", Message = "pick a server" });
        Assert.AreEqual(sessionAfterFirst, GetField<int>(flow, "_serverListSession"));
    }

    [Test]
    public void Empty_server_list_surfaces_message_and_disables_confirm()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        Dispatch(flow, NetOpcode.ServerList, new ServerListMsg { Servers = Array.Empty<GameServerEntryNet>() });
        Assert.IsFalse(LoginPacketServices.ServerSelect.HasSelectableNetRow());
    }

    [Test]
    public void Handoff_after_server_B_uses_B_dial_host_not_first_row()
    {
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.FromHosts(new[] { "127.0.0.1", "127.0.0.2" });
        object flow = CreateFlow(out _);
        var handoffB = new HandoffMsg
        {
            ZoneHost = "127.0.0.2",
            ZonePort = 9102,
            CharacterId = 1,
            Account = "acct",
            Token = "tok"
        };
        Task enter = (Task)FlowType.GetMethod("EnterZoneWithHandoff", InstanceAny)
            .Invoke(flow, new object[] { handoffB });
        enter.GetAwaiter().GetResult();
        Assert.AreEqual("127.0.0.2", _lastConnectHost);
        Assert.AreNotEqual("127.0.0.1", _lastConnectHost);
    }

    [Test]
    public void Double_confirm_while_select_in_flight_sends_once()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        NetTransport transport = slot[0];
        MethodInfo confirm = FlowType.GetMethod("ConfirmServerSelection", InstanceAny);
        Task first = (Task)confirm.Invoke(flow, new object[] { 1 });
        Assert.IsTrue(GetField<bool>(flow, "_selectServerInFlight"));
        WaitForOutboundBytes(transport, minBytes: 1);
        long bytesAfterFirst = OutboundBytesWritten(transport);
        Task second = (Task)confirm.Invoke(flow, new object[] { 1 });
        Assert.IsTrue(second.IsCompleted);
        Assert.AreEqual(bytesAfterFirst, OutboundBytesWritten(transport), "second confirm must not enqueue another frame");
        SetField(flow, "_selectServerInFlight", false);
        first.GetAwaiter().GetResult();
    }

    [Test]
    public void Hide_server_select_disposes_health_probes()
    {
        object flow = CreateFlow(out NetTransport[] slot);
        AttachLobby(flow, slot);
        SetField(flow, "_serverSelectUiVisible", true);
        Dispatch(flow, NetOpcode.ServerList, BuildServerList(
            new GameServerEntryNet { ServerId = 1, Name = "A", Status = "online", Host = "127.0.0.1", Port = 9 }));
        Assert.IsNotNull(GetField<object>(flow, "_healthProbes"));
        FlowType.GetMethod("OnServerSelectWindowHidden", InstanceAny).Invoke(flow, null);
        Assert.IsNull(GetField<object>(flow, "_healthProbes"));
    }

    [Test]
    public void Probe_scheduler_source_never_starts_second_inflight_per_server()
    {
        string source = System.IO.File.ReadAllText("Assets/Scripts/Networking/Net/ZoneHealthProbeService.cs");
        StringAssert.Contains("if (schedule.InFlight != 0 || now < schedule.NextDueUnixMs)", source);
        StringAssert.Contains("schedule.InFlight = 1", source);
        StringAssert.Contains("schedule.InFlight = 0", source);
        StringAssert.Contains("probeCts.Token.Register(() => resultTcs.TrySetResult(null))", source);
    }

    [Test]
    public void Hello_ack_stores_features_before_hello_flag()
    {
        string source = System.IO.File.ReadAllText("Assets/Scripts/Networking/Net/NetLobbyFlow.Flow.Core.cs");
        int featuresIdx = source.IndexOf("_lobbyHelloFeatures = ack.FeatureFlags", StringComparison.Ordinal);
        int helloIdx = source.IndexOf("_helloLobby = true", StringComparison.Ordinal);
        Assert.Greater(featuresIdx, 0);
        Assert.Greater(helloIdx, featuresIdx);
        StringAssert.Contains("Thread.MemoryBarrier()", source);
    }

    [Test]
    public void Zone_lobby_restart_requests_roster_not_select_server()
    {
        string source = System.IO.File.ReadAllText("Assets/Scripts/Networking/Net/NetSession.ZoneLobby.cs");
        StringAssert.Contains("_ = RequestRoster()", source);
        StringAssert.DoesNotContain("TryAutoSelectServerAfterRestartAsync", source);
    }

    [Test]
    public void Probe_rounding_clamps_positive_submillisecond_to_one_ms()
    {
        MethodInfo round = ProbeType.GetMethod("RoundProbePingMs", StaticAny);
        Assert.IsNotNull(round);
        Assert.AreEqual(1, round.Invoke(null, new object[] { 0.2 }));
        Assert.AreEqual(1, round.Invoke(null, new object[] { 0.49 }));
        Assert.AreEqual(2, round.Invoke(null, new object[] { 1.6 }));
    }

    [Test]
    public void Silent_tls_server_probe_completes_within_probe_timeout()
    {
        FineageWireConfig.ZoneHostAllowlist = NetZoneHostAllowlist.CreateLocalAllowlist();
        using X509Certificate2 cert = CreateTlsTestCertificateWithPrivateKey("fineage-silent-probe-test");
        FineageWireConfig.NetTlsSpkiPins = NetTlsSpki.ComputeSha256Pin(cert);
        using var server = StartTlsSilentServer(cert);

        object service = Activator.CreateInstance(ProbeType,
            new Action<Action>(a => a()),
            new ZoneHealthProbeService.PingSampleHandler((_, __) => { }));
        MethodInfo measure = ProbeType.GetMethod("MeasurePingAsync", InstanceAny);
        var entry = new GameServerEntryNet { ServerId = 42, Host = "127.0.0.1", Port = server.Port };

        var sw = System.Diagnostics.Stopwatch.StartNew();
        Task<int?> task = (Task<int?>)measure.Invoke(service, new object[] { entry, CancellationToken.None });
        Assert.IsNull(task.GetAwaiter().GetResult());
        Assert.Less(sw.ElapsedMilliseconds, 6000, "probe must not wait indefinitely on silent TLS accept");
        (service as IDisposable)?.Dispose();
    }

    static ServerListMsg BuildServerList(params GameServerEntryNet[] servers) =>
        new ServerListMsg { LastServerId = servers.Length > 0 ? servers[0].ServerId : 0, Servers = servers };

    object CreateFlow(out NetTransport[] transportSlot)
    {
        var slotHolder = new NetTransport[1];
        transportSlot = slotHolder;
        return Activator.CreateInstance(
            FlowType,
            new object[]
            {
                (Func<uint>)(() => 1u),
                (Action<Action>)(a => a()),
                (Action)(() => { }),
                (Action<int>)(_ => { }),
                (Action)(() => { }),
                (Func<HandoffMsg, Task>)(h =>
                {
                    _lastConnectHost = h.ZoneHost;
                    return Task.CompletedTask;
                }),
                (Func<NetTransport>)(() => slotHolder[0]),
                (Func<bool>)(() => false),
                (Func<bool>)(() => false),
                (Action<AuthResultMsg>)(_ => { }),
                (Action<CharacterRosterMsg>)(r => _lastRoster = r),
                null,
                (Action<HandoffMsg>)(_ => { })
            });
    }

    void AttachLobby(object flow, NetTransport[] slot)
    {
        NetTransport transport = CreateFakeConnectedTransport();
        slot[0] = transport;
        SetField(flow, "_lobby", transport);
        SetField(flow, "_serverListSession", GetField<int>(flow, "_flowSessionId"));
        SetField(flow, "_awaitingLoginUi", true);
    }

    NetTransport CreateFakeConnectedTransport()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var client = new TcpClient();
        client.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
        listener.Stop();

        var transport = new NetTransport(_ => { });
        SetPrivate(transport, "_client", client);
        AttachFakeConnectedStream(transport, new MemoryStream());
        _transportsToDispose.Add(transport);
        return transport;
    }

    static void PrimeServerSelectWindowForNetFlowTests(ServerSelectWindow serverWin)
    {
        VisualTreeAsset windowTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectWindow");
        VisualTreeAsset rowTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectRow");
        Assert.IsNotNull(windowTemplate, "ServerSelectWindow.uxml");
        Assert.IsNotNull(rowTemplate, "ServerSelectRow.uxml");

        VisualElement root = windowTemplate.Instantiate();
        SetPrivate(serverWin, "_windowEle", root);
        SetPrivate(serverWin, "_rowTemplate", rowTemplate);

        VisualElement shell = root.Q("NCLoginServerWnd") ?? root;
        SetPrivate(serverWin, "_listContentContainer", shell.Q<VisualElement>("ServerContainer"));
        SetPrivate(serverWin, "_confirmButton", shell.Q<Button>("ConfirmButton"));
        SetPrivate(serverWin, "_netStatusLabel", shell.Q<Label>("InfoMessage"));
    }

    static void AttachFakeConnectedStream(NetTransport transport, Stream stream)
    {
        SetPrivate(transport, "_stream", stream);
        object outbound = typeof(NetTransport).GetField("_outbound", InstanceAny).GetValue(transport);
        Assert.IsNotNull(outbound, "NetTransport._outbound");
        outbound.GetType()
            .GetMethod("Attach", InstanceAny, null, new[] { typeof(Stream) }, null)
            .Invoke(outbound, new object[] { stream });
    }

    static void SetPrivate(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, InstanceAny);
        Assert.IsNotNull(field, "field " + name + " on " + target.GetType().Name);
        field.SetValue(target, value);
    }

    static int ReadOutboundPumpQueueCount(NetTransport transport)
    {
        object outbound = typeof(NetTransport).GetField("_outbound", InstanceAny).GetValue(transport);
        object queue = outbound.GetType().GetField("_queue", InstanceAny).GetValue(outbound);
        return (int)queue.GetType().GetProperty("Count", InstanceAny).GetValue(queue);
    }

    static long OutboundBytesWritten(NetTransport transport)
    {
        var stream = (Stream)typeof(NetTransport).GetField("_stream", InstanceAny).GetValue(transport);
        return stream is MemoryStream memoryStream ? memoryStream.Length : stream.Position;
    }

    static void WaitForOutboundBytes(NetTransport transport, int minBytes, int timeoutMs = 2000)
    {
        var deadline = Stopwatch.StartNew();
        while (OutboundBytesWritten(transport) < minBytes && deadline.ElapsedMilliseconds < timeoutMs)
            Thread.Sleep(10);
        Assert.GreaterOrEqual(OutboundBytesWritten(transport), minBytes, "outbound pump must flush SelectServer frame");
    }

    sealed class SilentTlsListenerHandle : IDisposable
    {
        readonly TcpListener _listener;
        readonly CancellationTokenSource _cts;

        public int Port { get; }

        public SilentTlsListenerHandle(TcpListener listener, CancellationTokenSource cts)
        {
            _listener = listener;
            _cts = cts;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { /* ignore */ }
            try { _listener.Stop(); } catch { /* ignore */ }
            try { _cts.Dispose(); } catch { /* ignore */ }
        }
    }

    static X509Certificate2 CreateTlsTestCertificateWithPrivateKey(string commonName)
    {
        Type builderType = typeof(NetTlsClientEditModeTests).GetNestedType("TestX509Builder", BindingFlags.NonPublic);
        Assert.IsNotNull(builderType, "NetTlsClientEditModeTests.TestX509Builder");
        MethodInfo create = builderType.GetMethod(
            "CreateSelfSigned",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string), typeof(RSA), typeof(bool) },
            null);
        Assert.IsNotNull(create, "TestX509Builder.CreateSelfSigned");
        var key = RSA.Create(2048);
        return (X509Certificate2)create.Invoke(null, new object[] { commonName, key, false });
    }

    static SilentTlsListenerHandle StartTlsSilentServer(X509Certificate2 serverCert)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var cts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try
            {
                using TcpClient accepted = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                using var ssl = new SslStream(accepted.GetStream(), leaveInnerStreamOpen: false);
                await ssl.AuthenticateAsServerAsync(
                    serverCert,
                    clientCertificateRequired: false,
                    enabledSslProtocols: NetTlsClient.AllowedProtocols,
                    checkCertificateRevocation: false).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromMinutes(1), cts.Token).ConfigureAwait(false);
            }
            catch
            {
                // Expected on probe timeout / teardown.
            }
        });
        return new SilentTlsListenerHandle(listener, cts);
    }

    void GrantHello(object flow, uint features)
    {
        SetField(flow, "_lobbyHelloFeatures", features);
        SetField(flow, "_helloLobby", true);
    }

    void Dispatch(object flow, ushort opcode, object body)
    {
        byte[] payload = EncodePayload(opcode, body);
        var envelope = new PacketEnvelope { Opcode = opcode, Payload = payload };
        FlowType.GetMethod("DispatchLobbyEnvelope", InstanceAny).Invoke(flow, new object[] { envelope });
    }

    static byte[] EncodePayload(ushort opcode, object body) => opcode switch
    {
        NetOpcode.AuthResult => NetCodec.EncodeAuthResult((AuthResultMsg)body),
        NetOpcode.ServerList => NetCodec.EncodeServerList((ServerListMsg)body),
        NetOpcode.SelectServerResult => NetCodec.EncodeSelectServerResult((SelectServerResultMsg)body),
        NetOpcode.CharacterRoster => NetCodec.EncodeCharacterRoster((CharacterRosterMsg)body),
        NetOpcode.Reject => NetCodec.EncodeReject((RejectMsg)body),
        _ => Array.Empty<byte>()
    };

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, InstanceAny);
        Assert.IsNotNull(field, name);
        field.SetValue(target, value);
    }

    static T GetField<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, InstanceAny);
        return (T)field.GetValue(target);
    }

    static void PinLegacySingleton(Component component, Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", StaticAny);
        field.SetValue(null, component);
    }

    static Type FindType(string name)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = asm.GetType(name);
            if (type != null)
                return type;
        }

        Assert.Fail("missing type " + name);
        return null;
    }

    sealed class FlowStubGameManager : IGameManager
    {
        public int ProtocolVersion => 0;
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
        public void OnRelogin() { }
        public void OnDisconnect() { }
        public void QuitGame() { }
    }
}