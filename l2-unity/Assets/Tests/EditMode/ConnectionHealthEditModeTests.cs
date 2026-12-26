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
            case "ClickActionCommand": return new object[] { 1, 0, 0, 0, 0 };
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
    public void Movement_Attack_Skill_Pickup_Are_Dropped_While_Stalled()
    {
        Call("ResetForTests");
        
        Assert.IsTrue(IsPlayerAction("MoveToCommand"));
        Assert.IsTrue(IsPlayerAction("ClickActionCommand"));
        Assert.IsTrue(IsPlayerAction("ZonePickupRequestCommand"));
        Assert.IsTrue(IsPlayerAction("RequestMagicSkillUseCommand"));

        string zone = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Networking/Net/Domain/ZoneCommands.Helpers.cs"));
        StringAssert.Contains("ConnectionHealth.BlocksActions && ConnectionHealthActionGate.IsPlayerAction(command)", zone);
        StringAssert.DoesNotContain("Queue", zone);

        string session = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Networking/Net/NetSession.Commands.Core.cs"));
        foreach (string what in new[] { "MoveInput", "AttackRequest", "PickupRequest", "UseSkill", "RequestActionUse" })
            StringAssert.Contains("DropStalled(\"" + what + "\")", session);

        string click = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Controller/ClickManager.Move.Core.cs"));
        int block = click.IndexOf("ConnectionHealth.BlocksActions");
        int predict = click.IndexOf("PredictLocalMoveTo(_lastClickPosition)");
        Assert.Greater(block, 0);
        Assert.Less(block, predict, "click-to-move must be dropped before local prediction starts");

        string kb = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Controller/KeyboardMoveController.Helpers.cs"));
        StringAssert.Contains("ConnectionHealth.BlocksActions", kb);
    }

    [Test]
    public void Old_Movement_Destination_Is_Cleared_On_Stall_And_On_Recovery()
    {
        string health = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Networking/Net/ConnectionHealth.cs"));
        StringAssert.Contains("LocalCastStop.HaltQueuedLocomotion();", health);
        StringAssert.Contains("current != ConnectionHealthState.Connected || previous.Value != ConnectionHealthState.Connected", health);
    }

    [Test]
    public void Disconnect_Banner_Survives_Transition_To_Login_Screen()
    {
        Call("ResetForTests");
        var m = MonitorForTests;
        m.OnHelloAck(PingBit, PingBit);
        m.SetInWorld(true);
        Call("OnZoneSocketClosed");
        Assert.AreEqual((string)Prop("DisconnectedText"), (string)Prop("BannerText"));

        // Return to Login: local teardown + login UI init must not clear the banner.
        Call("OnLocalTeardown");
        TickLogin();
        Assert.AreEqual((string)Prop("DisconnectedText"), (string)Prop("BannerText"));

        string login = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/L2LoginUI.Ui.cs"));
        StringAssert.DoesNotContain("ConnectionHealth", login);
        Call("ResetForTests");
    }

    [Test]
    public void Stalled_Banner_Text_Shows_While_Stalled()
    {
        Call("ResetForTests");
        Assert.AreEqual("", (string)Prop("BannerText"));
        Assert.AreEqual("Connection unstable / waiting for server...", (string)Prop("StalledText"));
        Assert.AreEqual("Disconnected from server", (string)Prop("DisconnectedText"));
    }
}
