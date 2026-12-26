using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2947: OptionWnd Party Loot and Decline Duels, wired as in retail Interlude (OptionWnd.uc / DuelManager.uc).
/// Party invites run through the real invite paths and the frames that leave the real NetSession zone
/// transport over a loopback socket are decoded. Duel asks enter through the real zone dispatch and the
/// real shared DialogBox, and the answers are read back from the same socket.
/// </summary>
public sealed class PartyLootAndDeclineDuels2947EditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const int TargetId = 4242;

    readonly List<GameObject> _objects = new List<GameObject>();
    TcpListener _listener;
    TcpClient _client;
    TcpClient _server;
    NetworkStream _serverStream;
    NetTransport _transport;
    NetSession _session;
    NetSession _previousBoundSession;
    TargetManager _previousTargets;
    IZoneTransport _previousZoneTransport;
    DialogBoxWindow _dialog;
    DialogBoxWindow _previousDialog;
    SystemMessageTable _previousMessages;
    PacketApplyQueue _previousQueue;
    int _previousLoot;
    bool _previousLootSet;
    int _previousDecline;
    bool _previousDeclineSet;

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    [SetUp]
    public void SetUp()
    {
        _previousLootSet = PlayerPrefs.HasKey(AppliedGameOptions.PartyLootKey);
        _previousLoot = PlayerPrefs.GetInt(AppliedGameOptions.PartyLootKey, 0);
        _previousDeclineSet = PlayerPrefs.HasKey(AppliedGameOptions.DeclineDuelsKey);
        _previousDecline = PlayerPrefs.GetInt(AppliedGameOptions.DeclineDuelsKey, 0);
        _previousBoundSession = NetworkingPacketServices.BoundSession;
        _previousTargets = ControllerPacketServices.Targets;
        _previousZoneTransport = ZoneCommands.Transport;
        _previousDialog = DialogBoxPacketServices.Dialog;
        _previousMessages = TablePacketServices.SystemMessages;
        _previousQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _client = new TcpClient();
        _client.Connect((IPEndPoint)_listener.LocalEndpoint);
        _server = _listener.AcceptTcpClient();
        _serverStream = _server.GetStream();
        _serverStream.ReadTimeout = 5000;

        _transport = new NetTransport(_ => { });
        SetField(_transport, "_client", _client);
        SetField(_transport, "_stream", _client.GetStream());
        ((NetOutboundSendPump)typeof(NetTransport).GetField("_outbound", Priv).GetValue(_transport))
            .Attach(_client.GetStream());

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv)?.Invoke(_session, null);
        SetField(_session, "_zone", _transport);
        NetworkingPacketServices.Bind(session: _session);

        BindSelectedTarget(TargetId);

        // Main-thread apply runs inline so a dispatched duel ask is handled before the assertions.
        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));

        SystemMessageTable messages = new SystemMessageTable();
        messages.Initialize();
        TablePacketServices.Bind(systemMessages: messages);

        SysStringTable sysStrings = TablePacketServices.SysStrings;
        if (sysStrings != null)
            sysStrings.Initialize();

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/DialogBox");
        Assert.IsNotNull(uxml, "DialogBox.uxml must load");
        _dialog = NewObject("Duel2947DialogBox").AddComponent<DialogBoxWindow>();
        SetField(_dialog, "_windowTemplate", uxml);
        MethodInfo init = typeof(DialogBoxWindow).GetMethod("InitWindow", Any);
        Assert.IsNotNull(init, "DialogBoxWindow.InitWindow");
        init.Invoke(_dialog, new object[] { new VisualElement { name = "Duel2947HudRoot" } });
        _dialog.HideWindow();
        DialogBoxPacketServices.Bind(_dialog);
    }

    [TearDown]
    public void TearDown()
    {
        ZoneCommands.Unbind();
        if (_previousZoneTransport != null)
            ZoneCommands.Bind(_previousZoneTransport);
        NetworkingPacketServices.Bind(session: _previousBoundSession);
        ControllerPacketServices.Bind(targets: _previousTargets);
        DialogBoxPacketServices.Bind(_previousDialog);
        if (_previousMessages != null)
            TablePacketServices.Bind(systemMessages: _previousMessages);
        if (_previousQueue != null)
            QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);

        _transport?.Dispose();
        _server?.Close();
        _listener?.Stop();

        foreach (GameObject go in _objects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _objects.Clear();

        RestorePref(AppliedGameOptions.PartyLootKey, _previousLootSet, _previousLoot);
        RestorePref(AppliedGameOptions.DeclineDuelsKey, _previousDeclineSet, _previousDecline);
    }

    static void RestorePref(string key, bool wasSet, int value)
    {
        if (wasSet)
            PlayerPrefs.SetInt(key, value);
        else
            PlayerPrefs.DeleteKey(key);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, Priv);
        Assert.IsNotNull(f, target.GetType().Name + "." + name);
        f.SetValue(target, value);
    }

    GameObject NewObject(string name)
    {
        var go = new GameObject(name);
        _objects.Add(go);
        return go;
    }

    void BindSelectedTarget(int objectId)
    {
        GameObject targetGo = NewObject("PartyLoot2947Target");
        Entity entity = targetGo.AddComponent<Entity>();
        var identity = new EntityIdentity();
        identity.Id = objectId;
        entity.Identity = identity;
        TargetManager targets = NewObject("PartyLoot2947TargetManager").AddComponent<TargetManager>();
        SetField(targets, "_target", new TargetData(new ObjectData(targetGo)));
        ControllerPacketServices.Bind(targets: targets);
    }

    // ---------------------------------------------------------------- wire capture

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
        for (int i = 0; i < 20; i++)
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
        Assert.Fail("no frame with opcode 0x" + opcode.ToString("X4") + " arrived");
        return null;
    }

    PartyInviteRequestNetMsg ReadPartyInvite() =>
        NetCodec.DecodePartyInviteRequest(ReadPayload(NetOpcode.PartyInviteRequest));

    DuelCommandNetMsg ReadDuelAnswer()
    {
        DuelCommandNetMsg cmd = NetCodec.DecodeDuelCommand(ReadPayload(NetOpcode.DuelCommand));
        Assert.AreEqual(DuelCommandKind.Answer, cmd.Kind);
        return cmd;
    }

    void AssertNothingSent()
    {
        System.Threading.Thread.Sleep(150);
        Assert.IsFalse(_serverStream.DataAvailable, "no packet expected");
    }

    void AssertExactlyOneAnswerSent()
    {
        System.Threading.Thread.Sleep(150);
        Assert.IsFalse(_serverStream.DataAvailable, "exactly one answer expected");
    }

    // ---------------------------------------------------------------- invite paths

    void InviteFromActionWnd()
    {
        new StubAction((int)ActionType.PartyInvite).UseAction();
    }

    void InviteFromUserCommand()
    {
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestUserCommandCommand(16)), "/invite user command handled");
    }

    void InviteFromClanWindow()
    {
        CharacterInfoWindow wnd = NewObject("PartyLoot2947ClanWindow").AddComponent<CharacterInfoWindow>();
        SetField(wnd, "_clanSelectedId", TargetId);
        MethodInfo invite = typeof(CharacterInfoWindow).GetMethod("InviteSelectedToParty", Priv);
        Assert.IsNotNull(invite, "CharacterInfoWindow.InviteSelectedToParty");
        invite.Invoke(wnd, null);
    }

    void InviteFromChatCommand()
    {
        // /invite: ChatWindow -> ZoneCommands -> the bound FineageZoneTransport -> NetSession.
        ZoneCommands.Bind(new FineageZoneTransport());
        ChatWindow chat = NewObject("PartyLoot2947ChatWindow").AddComponent<ChatWindow>();
        MethodInfo execute = typeof(ChatWindow).GetMethod("ExecutePlayerCommand", Priv);
        Assert.IsNotNull(execute, "ChatWindow.ExecutePlayerCommand");
        execute.Invoke(chat, new object[] { new PlayerCommandData(16, PlayerCommand.INVITE, "/invite"), "" });
    }

    void AssertInvite(int mode)
    {
        PartyInviteRequestNetMsg invite = ReadPartyInvite();
        Assert.AreEqual(TargetId, invite.TargetObjectId);
        Assert.AreEqual(mode, invite.ItemDistribution);
    }

    [Test]
    public void Party_invite_from_ActionWnd_sends_applied_Party_Loot_0_to_4([Values(0, 1, 2, 3, 4)] int mode)
    {
        PlayerPrefs.SetInt(AppliedGameOptions.PartyLootKey, mode);
        InviteFromActionWnd();
        AssertInvite(mode);
    }

    [Test]
    public void Party_invite_from_invite_user_command_sends_applied_Party_Loot_0_to_4([Values(0, 1, 2, 3, 4)] int mode)
    {
        PlayerPrefs.SetInt(AppliedGameOptions.PartyLootKey, mode);
        InviteFromUserCommand();
        AssertInvite(mode);
    }

    [Test]
    public void Party_invite_from_clan_window_sends_applied_Party_Loot_0_to_4([Values(0, 1, 2, 3, 4)] int mode)
    {
        PlayerPrefs.SetInt(AppliedGameOptions.PartyLootKey, mode);
        InviteFromClanWindow();
        AssertInvite(mode);
    }

    [Test]
    public void Party_invite_from_chat_invite_command_sends_applied_Party_Loot_0_to_4([Values(0, 1, 2, 3, 4)] int mode)
    {
        PlayerPrefs.SetInt(AppliedGameOptions.PartyLootKey, mode);
        InviteFromChatCommand();
        AssertInvite(mode);
    }

    [Test]
    public void Party_invite_without_a_saved_Party_Loot_option_sends_Finders_Keepers()
    {
        PlayerPrefs.DeleteKey(AppliedGameOptions.PartyLootKey);
        InviteFromActionWnd();
        AssertInvite(0);
    }

    // ---------------------------------------------------------------- duel asks

    void ReceiveDuelAsk(bool party, string name)
    {
        var dispatch = (NetZoneDispatch)typeof(NetSession).GetField("_zoneDispatch", Priv).GetValue(_session);
        Assert.IsNotNull(dispatch, "NetSession._zoneDispatch");
        dispatch.Handle(new ZoneApplyPacket
        {
            Opcode = NetOpcode.DuelEvent,
            Body = new DuelEventNetMsg { Kind = DuelEventKind.Ask, Party = party, Name = name },
        });
    }

    void SetDeclineDuels(bool on) => PlayerPrefs.SetInt(AppliedGameOptions.DeclineDuelsKey, on ? 1 : 0);

    void PressDialog(string handler)
    {
        MethodInfo m = typeof(DialogBoxWindow).GetMethod(handler, Priv);
        Assert.IsNotNull(m, "DialogBoxWindow." + handler);
        m.Invoke(_dialog, null);
    }

    int DialogId()
    {
        object gate = typeof(DialogBoxWindow).GetField("_gate", Priv)?.GetValue(_dialog);
        Assert.IsNotNull(gate, "DialogBoxWindow._gate");
        PropertyInfo id = gate.GetType().GetProperty("Id", Any);
        if (id != null)
            return (int)id.GetValue(gate);
        FieldInfo f = gate.GetType().GetField("Id", Any) ?? gate.GetType().GetField("_id", Any);
        Assert.IsNotNull(f, "dialog gate Id");
        return (int)f.GetValue(gate);
    }

    [Test]
    public void Decline_Duels_on_answers_incoming_duel_ask_with_one_normal_decline_and_no_dialog([Values(false, true)] bool party)
    {
        SetDeclineDuels(true);
        ReceiveDuelAsk(party, "Challenger");

        Assert.IsFalse(_dialog.InUse, "no confirmation dialog while Decline Duels is on");
        DuelCommandNetMsg answer = ReadDuelAnswer();
        Assert.AreEqual(party, answer.Party, "same duel type as the ask");
        Assert.AreEqual(0, answer.Response, "normal decline");
        AssertExactlyOneAnswerSent();
    }

    [Test]
    public void Decline_Duels_off_shows_the_duel_confirmation_dialog([Values(false, true)] bool party)
    {
        SetDeclineDuels(false);
        ReceiveDuelAsk(party, "Challenger");

        Assert.IsTrue(_dialog.InUse, "confirmation dialog shown");
        Assert.AreEqual(DialogBoxIds.DuelAsk, DialogId());
        AssertNothingSent();

        PressDialog("HandleCancel");
        DuelCommandNetMsg answer = ReadDuelAnswer();
        Assert.AreEqual(0, answer.Response);
        Assert.AreEqual(party, answer.Party);
    }

    [Test]
    public void Decline_Duels_turned_back_off_shows_the_dialog_on_the_next_duel_ask([Values(false, true)] bool party)
    {
        SetDeclineDuels(true);
        ReceiveDuelAsk(party, "First");
        Assert.IsFalse(_dialog.InUse);
        Assert.AreEqual(0, ReadDuelAnswer().Response);

        SetDeclineDuels(false);
        ReceiveDuelAsk(party, "Second");
        Assert.IsTrue(_dialog.InUse, "next ask after turning Decline Duels off shows the dialog again");
        Assert.AreEqual(DialogBoxIds.DuelAsk, DialogId());
        AssertNothingSent();

        PressDialog("HandleOk");
        DuelCommandNetMsg accept = ReadDuelAnswer();
        Assert.AreEqual(1, accept.Response, "OK accepts");
        Assert.AreEqual(party, accept.Party);
        Assert.IsFalse(_dialog.InUse);
    }
}
