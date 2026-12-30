using UnityEngine.TestTools;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public class ConnectionHealthEditModeTests
{
    sealed class Clock
    {
        public long Now;
        public long Frequency = 1000; // 1 tick = 1 ms
        public long Read() => Now;
        public void Advance(double seconds) => Now += (long)(seconds * Frequency);
    }


    static System.Type FindType(string name)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(name);
            if (t != null)
                return t;
        }
        return null;
    }

    static System.Type HealthType => FindType("ConnectionHealth");

    static object Prop(string name)
    {
        Assert.IsNotNull(HealthType, "ConnectionHealth missing from Assembly-CSharp");
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
        var prop = HealthType.GetProperty(name, flags);
        if (prop != null)
            return prop.GetValue(null);
        var field = HealthType.GetField(name, flags);
        Assert.IsNotNull(field, name);
        return field.GetValue(null);
    }

    static void Call(string name)
    {
        HealthType.GetMethod(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Invoke(null, null);
    }

    static ConnectionHealthMonitor MonitorForTests => (ConnectionHealthMonitor)Prop("MonitorForTests");

    static void TickLogin()
    {
        HealthType.GetMethod("Tick", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Invoke(null, new object[] { null, false, false, null });
    }

    static bool IsPlayerAction(string commandTypeName)
    {
        System.Type gate = FindType("ConnectionHealthActionGate");
        System.Type cmd = FindType(commandTypeName);
        Assert.IsNotNull(cmd, commandTypeName);
        object instance = System.Activator.CreateInstance(cmd, CommandArgs(commandTypeName));
        return (bool)gate.GetMethod("IsPlayerAction").Invoke(null, new[] { instance });
    }

    static object[] CommandArgs(string name)
    {
        switch (name)
        {
            case "MoveToCommand": return new object[] { Vector3.zero, Vector3.one };
            case "ClickActionCommand": return new object[] { 1, 0, 0, 0, 0, false };
            case "ZonePickupRequestCommand": return new object[] { 1 };
            default: return new object[] { 1, 0, (byte)0 };
        }
    }

    const uint PingBit = 1u << 3;

    static ConnectionHealthMonitor NewInWorld(Clock c, bool featurePing)
    {
        var m = new ConnectionHealthMonitor(c.Read, c.Frequency);
        m.ResetSession();
        m.OnHelloAck(featurePing ? PingBit | 1u : 1u, PingBit);
        m.SetInWorld(true);
        return m;
    }

    static ConnectionHealthState Eval(ConnectionHealthMonitor m)
    {
        m.Evaluate(out ConnectionHealthState s);
        return s;
    }

    [Test]
    public void Connected_Stalled_Connected_And_Stalled_Disconnected()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        Assert.IsTrue(m.TryBeginPing(out _, out _));

        c.Advance(3.9);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));

        c.Advance(0.2);
        Assert.AreEqual(ConnectionHealthState.Stalled, Eval(m));
        Assert.IsTrue(m.BlocksActions);

        m.RecordInbound();
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        Assert.IsFalse(m.BlocksActions);

        c.Advance(4.5);
        Assert.AreEqual(ConnectionHealthState.Stalled, Eval(m));
        c.Advance(10.5);
        Assert.AreEqual(ConnectionHealthState.Disconnected, Eval(m));
        Assert.IsTrue(m.BlocksActions);
    }

    [Test]
    public void Stall_Is_Counted_From_Unanswered_Ping_When_It_Is_Later_Than_Last_Inbound()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        c.Advance(3.0);
        Assert.IsTrue(m.TryBeginPing(out uint nonce, out _));
        // 4s after last inbound but only 1s after the ping went out.
        c.Advance(1.0);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        c.Advance(3.1);
        Assert.AreEqual(ConnectionHealthState.Stalled, Eval(m));
        m.OnPong(nonce);
        // Pong is inbound too.
        m.RecordInbound();
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
    }

    [Test]
    public void Main_Thread_Freeze_Of_10s_With_Healthy_Link_Does_Not_Stall()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        // Main thread frozen for 10 s; the read thread and heartbeat keep running.
        for (int i = 0; i < 20; i++)
        {
            c.Advance(0.5);
            m.RecordInbound();
            m.Heartbeat();
        }
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        Assert.IsFalse(m.BlocksActions);
    }

    [Test]
    public void Whole_Process_Pause_Resets_Timers_On_Resume()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        m.Heartbeat();
        c.Advance(60); // OS sleep: every thread stopped, no inbound
        m.Heartbeat();
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
    }

    [Test]
    public void Loading_Screen_Resets_Timers()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        m.SetLoading(true);
        c.Advance(20);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        m.SetLoading(false);
        Assert.IsTrue(m.TryBeginPing(out _, out _));
        c.Advance(3.0);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        c.Advance(1.5);
        Assert.AreEqual(ConnectionHealthState.Stalled, Eval(m));
    }

    [Test]
    public void Server_Without_FeaturePing_Never_Receives_A_Ping()
    {
        var c = new Clock();
        var m = NewInWorld(c, false);
        Assert.IsFalse(m.FeaturePingGranted);
        for (int i = 0; i < 30; i++)
        {
            Assert.IsFalse(m.TryBeginPing(out _, out _));
            c.Advance(1.0);
            m.RecordInbound();
        }
    }

    [Test]
    public void No_Ping_Before_HelloAck_Or_Before_In_World_And_Only_One_In_Flight()
    {
        var c = new Clock();
        var m = new ConnectionHealthMonitor(c.Read, c.Frequency);
        m.SetInWorld(true);
        Assert.IsFalse(m.TryBeginPing(out _, out _), "no HelloAck yet");

        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(false);
        Assert.IsFalse(m.TryBeginPing(out _, out _), "not in world");

        m.SetInWorld(true);
        Assert.IsTrue(m.TryBeginPing(out uint n1, out _));
        c.Advance(5);
        Assert.IsFalse(m.TryBeginPing(out _, out _), "one unanswered ping at a time");
        m.OnPong(n1);
        Assert.IsFalse(m.TryBeginPing(out _, out _), "2 s interval after answer");
        c.Advance(2.0);
        Assert.IsTrue(m.TryBeginPing(out uint n2, out _));
        Assert.AreNotEqual(n1, n2);
    }

    [Test]
    public void Stalled_Banner_Text_Shows_While_Stalled()
    {
        Call("ResetForTests");
        Assert.AreEqual("", (string)Prop("BannerText"));
        Assert.AreEqual("Connection unstable / waiting for server...", (string)Prop("StalledText"));
        Assert.AreEqual("Disconnected from server", (string)Prop("DisconnectedText"));
    }

    // ---------- review round 2 ----------

    static void SetSharedState(string mode)
    {
        // mode: stalled | connected | disconnected-socket
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);
        if (mode == "connected")
            return;
        Assert.IsTrue(m.TryBeginPing(out _, out _));
        var f = typeof(ConnectionHealthMonitor).GetField("_unansweredPingSentAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var li = typeof(ConnectionHealthMonitor).GetField("_lastInbound", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var rf = typeof(ConnectionHealthMonitor).GetField("_resetFloor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        long back = (long)((mode == "stalled" ? 5.0 : 16.0) * System.Diagnostics.Stopwatch.Frequency);
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        f.SetValue(m, now - back);
        li.SetValue(m, now - back);
        rf.SetValue(m, now - back);
        m.Evaluate(out ConnectionHealthState s);
        Assert.AreEqual(mode == "stalled" ? ConnectionHealthState.Stalled : ConnectionHealthState.Disconnected, s, mode);
    }

    [Test]
    public void No_FeaturePing_And_60s_Silence_Stays_Connected()
    {
        var c = new Clock();
        var m = NewInWorld(c, false);
        c.Advance(60);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        Assert.IsFalse(m.BlocksActions);
    }

    [Test]
    public void FeaturePing_But_No_Unanswered_Ping_Does_Not_Stall_On_Silence()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        c.Advance(60);
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
    }

    [Test]
    public void Wake_From_Sleep_Before_Heartbeat_Thread_Runs_Does_Not_Disconnect()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        m.Heartbeat();
        Assert.IsTrue(m.TryBeginPing(out _, out _));
        c.Advance(60); // OS sleep while a Ping was unanswered; heartbeat thread has not run yet
        Assert.AreEqual(ConnectionHealthState.Connected, Eval(m));
        Assert.IsFalse(m.TimedOut);
    }

    [Test]
    public void Timeout_Disconnected_Is_Final_For_The_Session()
    {
        var c = new Clock();
        var m = NewInWorld(c, true);
        Assert.IsTrue(m.TryBeginPing(out uint n, out _));
        c.Advance(15.5);
        Assert.AreEqual(ConnectionHealthState.Disconnected, Eval(m));
        Assert.IsTrue(m.TimedOut);
        m.OnPong(n);
        m.RecordInbound();
        Assert.AreEqual(ConnectionHealthState.Disconnected, Eval(m));
        Assert.IsFalse(m.TryBeginPing(out _, out _));
    }

    sealed class FakeZoneTransport : IZoneTransport
    {
        public readonly System.Collections.Generic.List<string> Sent = new System.Collections.Generic.List<string>();
        public PlayerInfoInterlude PlayerInfo { get; set; }
        public bool TrySendGameCommand(INetworkCommand command) { Sent.Add(command.GetType().Name); return true; }
        public bool Connected => true;
        public bool HasSession => true;
        public ZoneConnectionState ConnectionState => ZoneConnectionState.InWorld;
        public int SessionObjectId => 1;
        public bool IsZoneLobbyActive => false;
        public void BeginZoneLobbyRestartToCharacterSelect() { }
        public void NotifyZoneLobbyFrontEndReady() { }
        public void CloseZoneLobbyForRelogin() { }
        public void BeginSession(string account, string password) { }
        public void SendMove(Vector3 fromUnity, Vector3 toUnity) { Sent.Add("SendMove"); }
        public void Disconnect() { }
        public void ReleaseSessionHost() { }
        public void NotifyDisconnected() { }
        public event System.Action OnDisconnected { add { } remove { } }
    }

    static System.Type Zc => FindType("ZoneCommands");

    static object ZoneTransportProp()
    {
        return Zc.GetProperty("Transport", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).GetValue(null);
    }

    static void BindZone(object transport)
    {
        Zc.GetMethod("Bind", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Invoke(null, new[] { transport });
    }

    static bool ZoneSend(object command)
    {
        return (bool)Zc.GetMethod("Send", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Invoke(null, new[] { command });
    }

    static object Cmd(string name) => System.Activator.CreateInstance(FindType(name), CommandArgs(name));

    [Test]
    public void Stalled_Link_Drops_Move_Attack_Skill_Pickup_And_Nothing_Is_Sent_After_Recovery()
    {
        object previous = ZoneTransportProp();
        var fake = new FakeZoneTransport();
        var sentBySession = new System.Collections.Generic.List<string>();
        var sessionType = FindType("NetSession");
        var observerField = sessionType.GetField("OutboundObserverForTests", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var go = new GameObject("NetSession-2897-test");
        try
        {
            BindZone(fake);
            Component session = go.AddComponent(sessionType);
            observerField.SetValue(null, new System.Action<string>(sentBySession.Add));

            // Healthy link: commands go through.
            SetSharedState("connected");
            Assert.IsTrue(ZoneSend(Cmd("MoveToCommand")));
            Assert.AreEqual(1, fake.Sent.Count);

            SetSharedState("stalled");
            fake.Sent.Clear();
            foreach (string c in new[] { "MoveToCommand", "ClickActionCommand", "RequestMagicSkillUseCommand", "ZonePickupRequestCommand" })
                Assert.IsFalse(ZoneSend(Cmd(c)), c + " must be dropped while stalled");
            foreach (string meth in new[] { "SendMove", "SendAttackRequest", "SendUseSkill", "SendPickupRequest", "SendActionUse" })
            {
                var mi = sessionType.GetMethod(meth);
                var args = meth == "SendMove" ? new object[] { 1, 2, 3 }
                    : meth == "SendUseSkill" ? new object[] { 1, 2, false }
                    : meth == "SendActionUse" ? new object[] { 2, false, false }
                    : meth == "SendAttackRequest" ? new object[] { 2, false }
                    : new object[] { 2 };
                mi.Invoke(session, args);
            }
            Assert.IsEmpty(fake.Sent, "nothing reaches the transport while stalled");
            Assert.IsEmpty(sentBySession, "nothing reaches the session sender while stalled");

            // Recovery: dropped actions must not be replayed.
            MonitorForTests.RecordInbound();
            MonitorForTests.OnPong(MonitorForTests.HasUnansweredPing ? CurrentNonce() : 0u);
            MonitorForTests.Evaluate(out ConnectionHealthState after);
            Assert.AreEqual(ConnectionHealthState.Connected, after);
            Assert.IsEmpty(fake.Sent, "dropped commands are not queued and do not burst on recovery");
            Assert.IsEmpty(sentBySession, "dropped session sends are not replayed on recovery");

            Assert.IsTrue(ZoneSend(Cmd("MoveToCommand")));
            Assert.AreEqual(1, fake.Sent.Count, "new commands after recovery go through");
        }
        finally
        {
            observerField.SetValue(null, null);
            UnityEngine.Object.DestroyImmediate(go);
            if (previous != null)
                BindZone(previous);
            else
                Zc.GetMethod("Clear", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Invoke(null, null);
            Call("ResetForTests");
        }
    }

    static uint CurrentNonce()
    {
        var f = typeof(ConnectionHealthMonitor).GetField("_unansweredNonce", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return (uint)f.GetValue(MonitorForTests);
    }

    [Test]
    public void Old_Move_Destination_Does_Not_Resume_After_Stall()
    {
        var pcType = FindType("PlayerController");
        var cps = FindType("ControllerPacketServices");
        var mtType = FindType("MovementTarget");
        var go = new GameObject("PlayerController-2897-test");
        var playerField = cps.GetField("_player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        object previousPlayer = playerField.GetValue(null);
        try
        {
            Component pc = go.AddComponent(pcType);
            cps.GetMethod("Bind").Invoke(null, BindArgs(cps, pc));
            object target = System.Activator.CreateInstance(mtType, new object[] { new Vector3(10f, 0f, 10f), 0f, true });
            pcType.GetMethod("MoveToPoint").Invoke(pc, new[] { target });
            var running = pcType.GetProperty("RunningToDestination");
            Assert.IsTrue((bool)running.GetValue(pc, null), "run started");

            SetSharedState("connected");
            TickWorld();

            // Stall begins: unanswered Ping older than 4 s, not yet evaluated.
            BackdateUnansweredPing(5.0);
            TickWorld();
            Assert.AreEqual(ConnectionHealthState.Stalled, MonitorForTests.State);
            Assert.IsFalse((bool)running.GetValue(pc, null), "stall stops the run");

            // Recovery.
            MonitorForTests.RecordInbound();
            MonitorForTests.OnPong(CurrentNonce());
            TickWorld();
            Assert.AreEqual(ConnectionHealthState.Connected, MonitorForTests.State);
            Assert.IsFalse((bool)running.GetValue(pc, null), "old destination does not resume after recovery");
            var args = new object[] { null };
            bool queued = (bool)pcType.GetMethod("TryGetQueuedMoveDestination").Invoke(pc, args);
            Assert.IsFalse(queued, "no queued destination remains");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            // Bind ignores null, so restore the previous player binding directly.
            playerField.SetValue(null, previousPlayer);
            Call("ResetForTests");
        }
    }

    static object _fakeZone;

    static void TickWorld()
    {
        if (_fakeZone == null)
        {
            System.Type tt = FindType("NetTransport");
            _fakeZone = System.Activator.CreateInstance(tt, new object[] { new System.Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
        }
        HealthType.GetMethod("Tick", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Invoke(null, new object[] { _fakeZone, true, false, null });
    }

    static void BackdateUnansweredPing(double seconds)
    {
        var m = MonitorForTests;
        if (!m.HasUnansweredPing) Assert.IsTrue(m.TryBeginPing(out _, out _), "ping begins");
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        long back = (long)(seconds * System.Diagnostics.Stopwatch.Frequency);
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        typeof(ConnectionHealthMonitor).GetField("_unansweredPingSentAt", F).SetValue(m, now - back);
        typeof(ConnectionHealthMonitor).GetField("_lastInbound", F).SetValue(m, now - back);
        typeof(ConnectionHealthMonitor).GetField("_resetFloor", F).SetValue(m, now - back);
    }

    static object[] BindArgs(System.Type cps, object player)
    {
        var mi = cps.GetMethod("Bind");
        var ps = mi.GetParameters();
        var args = new object[ps.Length];
        for (int i = 0; i < ps.Length; i++)
            args[i] = ps[i].Name == "player" ? player : null;
        return args;
    }

    [Test]
    public void HandleZoneClosed_Latches_Disconnect_Banner_Through_Login_Transition()
    {
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);

        var sessionType = FindType("NetSession");
        var go = new GameObject("NetSession-2898-test");
        try
        {
            Component session = go.AddComponent(sessionType);
            System.Type tt = FindType("NetTransport");
            object zone = System.Activator.CreateInstance(tt, new object[] { new System.Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
            sessionType.GetField("_zone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(session, zone);
            sessionType.GetMethod("HandleZoneClosed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(session, new object[] { zone, "eof" });
            Assert.AreEqual((string)Prop("DisconnectedText"), (string)Prop("BannerText"));

            // Session-lost flow ends in local teardown and the Login screen.
            sessionType.GetMethod("DisconnectSession").Invoke(session, new object[] { "disconnect" });
            TickLogin();
            Assert.AreEqual((string)Prop("DisconnectedText"), (string)Prop("BannerText"), "banner survives the return to Login");

            // A new login attempt clears it.
            Call("OnLoginAttempt");
            Assert.AreEqual("", (string)Prop("BannerText"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            Call("ResetForTests");
        }
    }

    [Test]
    public void Fifteen_Seconds_Without_Pong_Closes_The_Zone_Exactly_Once()
    {
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);

        var sessionType = FindType("NetSession");
        const System.Reflection.BindingFlags I = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var go = new GameObject("NetSession-2898-timeout");
        try
        {
            Component session = go.AddComponent(sessionType);
            System.Type tt = FindType("NetTransport");
            object zone = System.Activator.CreateInstance(tt, new object[] { new System.Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
            sessionType.GetField("_zone", I).SetValue(session, zone);
            sessionType.GetProperty("SessionObjectId", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).SetValue(session, 1, null);

            var tick = sessionType.GetMethod("TickConnectionHealth", I);
            Assert.IsNotNull(tick, "TickConnectionHealth");
            tick.Invoke(session, null); // sends first ping, connected
            Assert.IsTrue(m.HasUnansweredPing || m.State == ConnectionHealthState.Connected);

            BackdateUnansweredPingIfAny(16.0);
            int epochBefore = ZoneEpoch(sessionType, session);
            tick.Invoke(session, null);
            Assert.AreEqual(ConnectionHealthState.Disconnected, m.State);
            Assert.IsTrue(m.TimedOut);
            Assert.IsNull(sessionType.GetField("_zone", I).GetValue(session), "zone closed by timeout");
            int epochAfter = ZoneEpoch(sessionType, session);

            // Put the same dead transport back as if a late callback re-armed it: must not close again.
            sessionType.GetField("_zone", I).SetValue(session, zone);
            tick.Invoke(session, null);
            Assert.AreEqual(epochAfter, ZoneEpoch(sessionType, session), "timeout closes the zone only once");
            Assert.Greater(epochAfter, epochBefore);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            Call("ResetForTests");
        }
    }

    static int ZoneEpoch(System.Type sessionType, object session)
    {
        var p = sessionType.GetProperty("ZoneEpoch", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (p != null) return (int)p.GetValue(session, null);
        return (int)sessionType.GetField("ZoneEpoch", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session);
    }

    static void BackdateUnansweredPingIfAny(double seconds)
    {
        var m = MonitorForTests;
        if (!m.HasUnansweredPing)
            Assert.IsTrue(m.TryBeginPing(out _, out _));
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        long back = (long)(seconds * System.Diagnostics.Stopwatch.Frequency);
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        typeof(ConnectionHealthMonitor).GetField("_unansweredPingSentAt", F).SetValue(m, now - back);
        typeof(ConnectionHealthMonitor).GetField("_lastInbound", F).SetValue(m, now - back);
        typeof(ConnectionHealthMonitor).GetField("_resetFloor", F).SetValue(m, now - back);
    }

    [Test]
    public void Login_Attempt_After_HandleZoneClosed_Clears_Banner_And_Unblocks_Actions()
    {
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);
        var sessionType = FindType("NetSession");
        const System.Reflection.BindingFlags I = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var go = new GameObject("NetSession-2898-login");
        try
        {
            Component session = go.AddComponent(sessionType);
            System.Type tt = FindType("NetTransport");
            object zone = System.Activator.CreateInstance(tt, new object[] { new System.Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
            sessionType.GetField("_zone", I).SetValue(session, zone);
            sessionType.GetMethod("HandleZoneClosed", I).Invoke(session, new object[] { zone, "eof" });
            Assert.AreEqual((string)Prop("DisconnectedText"), (string)Prop("BannerText"));

            // New login attempt without DisconnectSession.
            Call("OnLoginAttempt");
            Assert.AreEqual("", (string)Prop("BannerText"));
            Assert.IsFalse((bool)HealthType.GetProperty("BlocksActions").GetValue(null));
            Assert.AreEqual(ConnectionHealthState.Connected, m.State);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            Call("ResetForTests");
        }
    }

    [Test]
    public void Pong_Through_OnZonePacket_Answers_Ping_Without_Warnings()
    {
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);
        Assert.IsTrue(m.TryBeginPing(out uint nonce, out long ts));
        Assert.IsTrue(m.HasUnansweredPing);

        var sessionType = FindType("NetSession");
        var go = new GameObject("NetSession-2898-pong");
        try
        {
            Component session = go.AddComponent(sessionType);
            var envelope = new Fineage.Net.Contract.PacketEnvelope
            {
                Opcode = Fineage.Net.Contract.NetOpcode.Pong,
                Payload = Fineage.Net.Contract.NetCodec.EncodePong(new Fineage.Net.Contract.PongMsg { Nonce = nonce, ClientTimestamp = ts })
            };
            var onZonePacket = sessionType.GetMethod("OnZonePacket", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(onZonePacket, "OnZonePacket");
            Assert.DoesNotThrow(() => onZonePacket.Invoke(session, new object[] { envelope }));
            Assert.IsFalse(m.HasUnansweredPing, "Pong answers the outstanding Ping");
            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            Call("ResetForTests");
        }
    }
}
