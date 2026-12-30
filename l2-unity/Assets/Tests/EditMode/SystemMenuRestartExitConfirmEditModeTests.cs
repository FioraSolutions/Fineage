using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2903: System Menu Restart / Exit Game ask through the original Interlude DialogBox (style 4, sysmsg 126 / 125)
/// instead of the Play Report ExitWindow, and the confirm / cancel / double-click / busy-dialog / refusal paths.
/// </summary>
public sealed class SystemMenuRestartExitConfirmEditModeTests
{
    sealed class FakeHost : SystemMenuExitConfirmFlow.IHost
    {
        public bool DialogInUse { get; set; }
        public bool ZoneConnected { get; set; } = true;
        public bool SendResult = true;
        public int HideCalls;
        public int Shown;
        public int RestartSent;
        public int QuitCalls;
        public int LastDialogId;
        public string LastMessage;
        public readonly List<string> Lines = new List<string>();
        public readonly List<string> Errors = new List<string>();
        Action _ok;
        Action _cancel;

        public void HideDialog()
        {
            HideCalls++;
            DialogInUse = false;
            _ok = null;
            _cancel = null;
        }

        public bool ShowConfirm(int dialogId, string message, Action onOk, Action onCancel)
        {
            if (DialogInUse)
                return false;
            DialogInUse = true;
            Shown++;
            LastDialogId = dialogId;
            LastMessage = message;
            _ok = onOk;
            _cancel = onCancel;
            return true;
        }

        public string SysMsgText(int id) => "sysmsg:" + id;

        public bool SendRestartRequest()
        {
            if (!SendResult)
                return false;
            RestartSent++;
            return true;
        }

        public void QuitGame() => QuitCalls++;
        public void ShowSystemLine(string text) => Lines.Add(text);
        public void LogError(string message) => Errors.Add(message);

        public void PressOk()
        {
            Action ok = _ok;
            DialogInUse = false;
            _ok = null;
            _cancel = null;
            ok?.Invoke();
        }

        public void PressCancel()
        {
            Action cancel = _cancel;
            DialogInUse = false;
            _ok = null;
            _cancel = null;
            cancel?.Invoke();
        }
    }

    static string ReadAsset(string relative) =>
        File.ReadAllText(Path.Combine(Application.dataPath, relative));

    [Test]
    public void System_menu_restart_and_exit_no_longer_open_the_play_report_exit_window()
    {
        string commands = ReadAsset("Scripts/UI/Game/SystemMenuCommands.cs");
        Assert.That(commands, Does.Not.Contain("Exit.OpenWindow"));
        Assert.That(commands, Does.Contain("OnRestartClicked"));
        Assert.That(commands, Does.Contain("OnExitClicked"));
    }

    [Test]
    public void Question_ids_are_the_interlude_system_menu_rows()
    {
        // SystemMenuWnd.uc: btnRestart -> GetSystemMessage(126), btnQuit -> GetSystemMessage(125), DialogShow(4, ...).
        Assert.AreEqual(126, SystemMenuExitConfirmFlow.RestartQuestionSysMsg);
        Assert.AreEqual(125, SystemMenuExitConfirmFlow.ExitQuestionSysMsg);

        string table = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data/Meta/SystemMsg_Classic-eu.txt"));
        Assert.That(table, Does.Contain("id=126\tUNK_0=1\tmessage=[Do you wish to exit to the character select screen?"));
        Assert.That(table, Does.Contain("id=125\tUNK_0=1\tmessage=[Do you wish to exit the game?"));
    }

    [Test]
    public void Dialog_ids_do_not_collide_with_trade_and_party()
    {
        // DialogBoxIds lives in Assembly-CSharp: trade request 0, trade count 1, party invitation 2.
        string ids = ReadAsset("Scripts/UI/Game/Dialog/DialogBoxStyle.cs");
        Assert.That(ids, Does.Contain("TradeRequest = 0"));
        Assert.That(ids, Does.Contain("TradeItemCount = 1"));
        Assert.That(ids, Does.Contain("PartyInvitation = 2"));
        var used = new[] { 0, 1, 2 };
        CollectionAssert.DoesNotContain(used, SystemMenuExitConfirmFlow.RestartDialogId);
        CollectionAssert.DoesNotContain(used, SystemMenuExitConfirmFlow.ExitDialogId);
        Assert.AreNotEqual(SystemMenuExitConfirmFlow.RestartDialogId, SystemMenuExitConfirmFlow.ExitDialogId);
    }

    [Test]
    public void Restart_shows_style4_question_with_sysmsg_126()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();

        Assert.AreEqual(1, host.Shown);
        Assert.AreEqual(SystemMenuExitConfirmFlow.RestartDialogId, host.LastDialogId);
        Assert.AreEqual("sysmsg:126", host.LastMessage);
        Assert.AreEqual(0, host.RestartSent, "nothing is sent before OK");
        Assert.IsTrue(flow.ConfirmOpen);
    }

    [Test]
    public void Exit_shows_style4_question_with_sysmsg_125()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnExitClicked();

        Assert.AreEqual(1, host.Shown);
        Assert.AreEqual(SystemMenuExitConfirmFlow.ExitDialogId, host.LastDialogId);
        Assert.AreEqual("sysmsg:125", host.LastMessage);
        Assert.AreEqual(0, host.QuitCalls, "nothing quits before OK");
    }

    [Test]
    public void Restart_ok_sends_one_request_and_cancel_sends_nothing()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        host.PressCancel();
        Assert.AreEqual(0, host.RestartSent);
        Assert.IsFalse(flow.ConfirmOpen);

        flow.OnRestartClicked();
        Assert.AreEqual(2, host.Shown, "after Cancel the row asks again");
        host.PressOk();
        Assert.AreEqual(1, host.RestartSent);
        Assert.IsTrue(flow.RestartPending);
        Assert.IsFalse(flow.ConfirmOpen);
    }

    [Test]
    public void Exit_ok_quits_once_and_cancel_does_not_quit()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnExitClicked();
        host.PressCancel();
        Assert.AreEqual(0, host.QuitCalls);

        flow.OnExitClicked();
        host.PressOk();
        Assert.AreEqual(1, host.QuitCalls);
    }

    [Test]
    public void Double_click_on_restart_opens_one_dialog_and_ok_sends_once()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        flow.OnRestartClicked();
        flow.OnRestartClicked();

        Assert.AreEqual(1, host.Shown);
        Assert.AreEqual(0, host.HideCalls, "the same question is not torn down and re-raised");

        host.PressOk();
        Assert.AreEqual(1, host.RestartSent);

        // Clicking Restart again while the server has not answered does not ask or send again.
        flow.OnRestartClicked();
        Assert.AreEqual(1, host.Shown);
        Assert.AreEqual(1, host.RestartSent);
    }

    [Test]
    public void Double_click_on_exit_opens_one_dialog_and_quits_once()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnExitClicked();
        flow.OnExitClicked();
        Assert.AreEqual(1, host.Shown);

        host.PressOk();
        host.PressOk();
        Assert.AreEqual(1, host.QuitCalls);
    }

    [Test]
    public void Another_open_dialog_is_replaced_like_DialogHide_in_SystemMenuWnd()
    {
        var host = new FakeHost { DialogInUse = true }; // e.g. a trade request question is up
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();

        Assert.AreEqual(1, host.HideCalls, "SystemMenuWnd.uc calls DialogHide() before DialogShow");
        Assert.AreEqual(1, host.Shown, "the click is not silently ignored");
        Assert.AreEqual("sysmsg:126", host.LastMessage);
        Assert.IsEmpty(host.Errors);
    }

    [Test]
    public void Exit_click_while_restart_question_is_open_replaces_it_with_the_exit_question()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        flow.OnExitClicked();

        Assert.AreEqual(1, host.HideCalls);
        Assert.AreEqual(2, host.Shown);
        Assert.AreEqual("sysmsg:125", host.LastMessage);

        host.PressOk();
        Assert.AreEqual(1, host.QuitCalls);
        Assert.AreEqual(0, host.RestartSent, "the replaced restart question must not answer");
    }

    [Test]
    public void Server_refusal_in_combat_shows_sysmsg_102_and_allows_retry()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        host.PressOk();
        Assert.IsTrue(flow.RestartPending);

        string text = flow.OnRestartRefused("restart_combat");
        Assert.AreEqual("sysmsg:102", text);
        Assert.IsFalse(flow.RestartPending, "pending state is reset after a refusal");

        flow.OnRestartClicked();
        Assert.AreEqual(2, host.Shown, "the player can ask again later");
        host.PressOk();
        Assert.AreEqual(2, host.RestartSent);
    }

    [Test]
    public void Refusal_texts_follow_the_zone_restart_codes()
    {
        var flow = new SystemMenuExitConfirmFlow(new FakeHost());
        Assert.AreEqual("sysmsg:102", flow.RefusalText("restart_combat"));
        Assert.AreEqual("sysmsg:779", flow.RefusalText("restart_festival"));
        Assert.That(flow.RefusalText("restart_store"), Does.Contain("private store"));
        Assert.That(flow.RefusalText("restart_enchant"), Does.Contain("enchanting"));
    }

    [Test]
    public void Unsent_request_does_not_leave_restart_pending()
    {
        var host = new FakeHost { SendResult = false };
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        host.PressOk();

        Assert.IsFalse(flow.RestartPending);
        Assert.AreEqual(1, host.Errors.Count);
    }

    [Test]
    public void Lost_zone_connection_releases_a_pending_restart()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        host.PressOk();
        Assert.IsTrue(flow.RestartPending);

        host.ZoneConnected = false;
        flow.OnRestartClicked();
        Assert.AreEqual(2, host.Shown);
    }

    [Test]
    public void Restart_response_handler_routes_refusal_to_the_menu_flow()
    {
        string handlers = ReadAsset("Scripts/Networking/Net/NetZoneDispatch.Handlers.cs");
        Assert.That(handlers, Does.Contain("SystemMenuExitConfirm.OnRestartRefused(restart.Code)"));
        Assert.That(handlers, Does.Contain("SystemMenuExitConfirm.Flow.OnRestartAccepted()"));
    }

    // ------------------------------------------------- session loss (#2903, Claude review)

    const System.Reflection.BindingFlags AnyStatic =
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
    const System.Reflection.BindingFlags AnyInstance =
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

    static Type AssemblyCSharpType(string name)
    {
        foreach (System.Reflection.Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(name);
            if (t != null)
                return t;
        }
        Assert.Fail(name + " not found in any loaded assembly");
        return null;
    }

    /// <summary>The static System Menu flow, the one that survives a relogin.</summary>
    static SystemMenuExitConfirmFlow StaticFlow()
    {
        var prop = AssemblyCSharpType("SystemMenuExitConfirm").GetProperty("Flow", AnyStatic);
        Assert.IsNotNull(prop, "SystemMenuExitConfirm.Flow");
        return (SystemMenuExitConfirmFlow)prop.GetValue(null);
    }

    static void SetPending(SystemMenuExitConfirmFlow flow, bool value)
    {
        var field = typeof(SystemMenuExitConfirmFlow).GetField("_restartPending", AnyInstance);
        Assert.IsNotNull(field, "_restartPending");
        field.SetValue(flow, value);
    }

    [Test]
    public void Restart_confirmed_then_session_lost_then_reconnected_asks_and_sends_again()
    {
        var host = new FakeHost();
        var flow = new SystemMenuExitConfirmFlow(host);

        flow.OnRestartClicked();
        host.PressOk();
        Assert.AreEqual(1, host.RestartSent);
        Assert.IsTrue(flow.RestartPending);

        // The connection drops before RestartResponse and the player logs in again: the zone is connected,
        // so the "pending but disconnected" escape does not apply.
        flow.OnSessionLost();
        host.ZoneConnected = true;

        flow.OnRestartClicked();
        Assert.AreEqual(2, host.Shown, "Restart after relogin must ask again, not be ignored");
        host.PressOk();
        Assert.AreEqual(2, host.RestartSent, "Restart after relogin must send RequestRestart again");
    }

    [Test]
    public void Zone_socket_close_resets_the_static_menu_flow()
    {
        SystemMenuExitConfirmFlow flow = StaticFlow();
        flow.OnSessionLost();
        SetPending(flow, true);

        Type sessionType = AssemblyCSharpType("NetSession");
        var go = new GameObject("NetSession-2903-test");
        try
        {
            Component session = go.AddComponent(sessionType);
            Type transportType = AssemblyCSharpType("NetTransport");
            object zone = Activator.CreateInstance(transportType, new object[] { new Action<Fineage.Net.Contract.PacketEnvelope>(_ => { }), null });
            var zoneField = sessionType.GetField("_zone", AnyInstance);
            Assert.IsNotNull(zoneField, "NetSession._zone");
            zoneField.SetValue(session, zone);

            var closed = sessionType.GetMethod("HandleZoneClosed", AnyInstance);
            Assert.IsNotNull(closed, "NetSession.HandleZoneClosed");
            closed.Invoke(session, new object[] { zone, "closed" });

            Assert.IsFalse(flow.RestartPending, "HandleZoneClosed must reset the pending System Menu restart");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            flow.OnSessionLost();
        }
    }

    [Test]
    public void Local_session_teardown_resets_the_static_menu_flow()
    {
        SystemMenuExitConfirmFlow flow = StaticFlow();
        flow.OnSessionLost();
        SetPending(flow, true);

        Type sessionType = AssemblyCSharpType("NetSession");
        var go = new GameObject("NetSession-2903-teardown-test");
        try
        {
            Component session = go.AddComponent(sessionType);
            var disconnect = sessionType.GetMethod("DisconnectSession", AnyInstance);
            Assert.IsNotNull(disconnect, "NetSession.DisconnectSession");
            disconnect.Invoke(session, new object[] { "test" });

            Assert.IsFalse(flow.RestartPending, "DisconnectSession must reset the pending System Menu restart");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            flow.OnSessionLost();
        }
    }
}
