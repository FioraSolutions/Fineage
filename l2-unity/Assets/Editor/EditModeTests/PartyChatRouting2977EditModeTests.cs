using System;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2977: Party roster and join-result must not spam All chat; decline uses client sysmsg 305; server sysmsgs use SystemMsgWnd.
/// </summary>
public sealed class PartyChatRouting2977EditModeTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    readonly List<GameObject> _objects = new List<GameObject>();

    ChatWindow _chat;
    SystemMsgWindow _system;
    NetSession _session;
    PartyApplyService _partyApply;
    PacketApplyQueue _previousQueue;
    SystemMessageTable _previousMessages;
    MessagePacketApply _previousApply;
    ChatWindow _previousChat;

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    [SetUp]
    public void SetUp()
    {
        _previousQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
            .GetField("_applyQueue", Static).GetValue(null);
        _previousMessages = TablePacketServices.SystemMessages;
        _previousApply = MessagePacketServices.MessageApply;
        _previousChat = MessagePacketServices.Chat;

        QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));
        SystemMessageTable messages = new SystemMessageTable();
        messages.Initialize();
        TablePacketServices.Bind(systemMessages: messages);

        SysStringTable sysStrings = TablePacketServices.SysStrings;
        sysStrings?.Initialize();

        L10nRuntime.Catalog = LocalizationCatalog.LoadFromResources(UnityLocalizationLog.Instance);

        BuildChatUi();
        NetChatFeed.Reset();

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv).Invoke(_session, null);
        SetField(_session, "_party", null);

        _partyApply = new PartyApplyService(null);
        SetField(_session, "_party", _partyApply);
    }

    [TearDown]
    public void TearDown()
    {
        NetChatFeed.Reset();
        if (_previousQueue != null)
            QueueApplyIncomingPacketServices.Bind(applyQueue: _previousQueue);
        if (_previousMessages != null)
            TablePacketServices.Bind(systemMessages: _previousMessages);
        MessagePacketServices.Bind(messageApply: _previousApply, chat: _previousChat);

        foreach (GameObject go in _objects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _objects.Clear();
    }

    void BuildChatUi()
    {
        var rootGo = new GameObject("Party2977HudRoot");
        _objects.Add(rootGo);
        var root = new VisualElement { name = "HudRoot" };
        root.style.width = 400;
        root.style.height = 400;

        _system = SystemMsgWindow.Ensure();
        _objects.Add(_system.gameObject);
        InitL2Window(_system, root);
        ScrollView sysList = GetField(_system, "_windowEle") is VisualElement sysEle
            ? sysEle.Q<ScrollView>("SystemMsgList")
            : null;
        SetField(_system, "_list", sysList);
        SetField(_system, "_content", sysEle?.Q<VisualElement>("SystemMsgContent"));
        SetField(_system, "_ready", true);

        _chat = rootGo.AddComponent<ChatWindow>();
        _chat._tabs = BuildTabs();
        InitL2Window(_chat, root);
        typeof(ChatWindow).GetMethod("CreateTabs", Priv).Invoke(_chat, null);
        typeof(ChatWindow).GetProperty("Ready", Priv).SetValue(_chat, true);

        var apply = new MessagePacketApply(
            _chat,
            _system,
            new PacketApplyQueue(new InlinePump()),
            TablePacketServices.SystemMessages,
            TablePacketServices.SkillNames);
        MessagePacketServices.Bind(messageApply: apply, chat: _chat);
    }

    static void InitL2Window(L2Window window, VisualElement root)
    {
        typeof(L2Window).GetMethod("EnsureAssetsLoaded", Priv | BindingFlags.Public)?.Invoke(window, null);
        typeof(L2Window).GetMethod("InitWindow", Priv).Invoke(window, new object[] { root });
    }

    static List<ChatTab> BuildTabs()
    {
        var tabs = new List<ChatTab>();
        foreach (ChatType type in new[]
                 {
                     ChatType.GENERAL, ChatType.TRADE, ChatType.PARTY, ChatType.CLAN, ChatType.ALLIANCE
                 })
        {
            var tab = new ChatTab();
            SetField(tab, "_chatType", type);
            SetField(tab, "_tabName", type.ToString());
            tabs.Add(tab);
        }
        return tabs;
    }

    static int CountChatLines(ChatType? onlyType = null)
    {
        ChatWindow chat = MessagePacketServices.Chat;
        Assert.IsNotNull(chat);
        int total = 0;
        foreach (ChatTab tab in chat._tabs)
        {
            if (onlyType.HasValue && tab.ChatType != onlyType.Value)
                continue;
            total += CountVisibleLabels(tab);
        }
        return total;
    }

    static int CountVisibleLabels(ChatTab tab)
    {
        var labels = GetField(tab, "_labelArray") as DataLabel[];
        if (labels == null)
            return 0;
        int n = 0;
        for (int i = 0; i < labels.Length; i++)
        {
            if (labels[i] == null || !labels[i].IsVisible())
                continue;
            string t = labels[i].GetLabel().text;
            if (!string.IsNullOrEmpty(t))
                n++;
        }
        return n;
    }

    SystemMsgWindow SystemWindow => _system != null ? _system : SystemMsgWindow.Ensure();

    int SystemLineCount()
    {
        var lines = GetField(SystemWindow, "_lines") as List<Label>;
        return lines?.Count ?? 0;
    }

    string LastSystemLineText()
    {
        var lines = GetField(SystemWindow, "_lines") as List<Label>;
        Assert.IsNotNull(lines);
        Assert.Greater(lines.Count, 0);
        return lines[lines.Count - 1].text;
    }

    static NetPartyMemberList SampleRoster(int count)
    {
        var members = new NetPartyMemberEntry[count];
        for (int i = 0; i < count; i++)
        {
            members[i] = new NetPartyMemberEntry
            {
                ObjectId = 1000 + i,
                Name = "perf1bot" + i,
                Level = 10,
                ClassId = 0
            };
        }

        return new NetPartyMemberList
        {
            LeaderObjectId = members.Length > 0 ? members[0].ObjectId : 0,
            PartyId = 42,
            Members = members
        };
    }

    void ApplyMemberListViaSession(NetPartyMemberList list)
    {
        var wire = new PartyMemberListNetMsg
        {
            LeaderObjectId = list.LeaderObjectId,
            PartyId = list.PartyId,
            Members = Array.ConvertAll(list.Members ?? Array.Empty<NetPartyMemberEntry>(), e =>
                new PartyMemberEntryNet
                {
                    ObjectId = e.ObjectId,
                    Name = e.Name,
                    Level = e.Level,
                    ClassId = e.ClassId
                })
        };
        typeof(NetSession).GetMethod("ApplyPartyMemberList", Priv).Invoke(_session, new object[] { wire });
        DrainQueue();
    }

    void ApplyJoinResultViaSession(int response)
    {
        typeof(NetSession).GetMethod("ApplyPartyJoinResult", Priv)
            .Invoke(_session, new object[] { new PartyJoinResultNetMsg { Response = response } });
        DrainQueue();
    }

    void ApplyJoinResultFallbackOnly(int response)
    {
        SetField(_session, "_party", null);
        PartyIncomingApply.ApplyJoinResult(response);
        DrainQueue();
    }

    void ApplyMemberListFallbackOnly(NetPartyMemberList list)
    {
        SetField(_session, "_party", null);
        PartyIncomingApply.ApplyMemberList(list);
        DrainQueue();
    }

    static void DrainQueue() => NetChatFeed.Flush();

    void ApplyServerSystemMessage(int id, string playerName)
    {
        string line = InterludeSystemMsgFormat.Format(id, playerName);
        typeof(NetSession).GetMethod("ApplySystemMessage", Priv).Invoke(_session,
            new object[] { new SystemMessageNetMsg { Id = id, Text = line } });
        DrainQueue();
        NetChatFeed.Flush();
    }

    void ReceivePartyChatLine(string speaker, string text)
    {
        ChatTypeData data = ChatTypes.GetById((int)ChatType.PARTY);
        Assert.IsNotNull(data);
        var message = new CreatureMessage(speaker, text, data);
        MessagePacketServices.ApplyMessage(a => a.CreatureSay(message));
        DrainQueue();
    }

    [Test]
    public void PartyMemberList_zero_members_updates_roster_without_chat_lines()
    {
        int chatBefore = CountChatLines();
        ApplyMemberListViaSession(SampleRoster(0));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(0, PartyPacketServices.LastMemberList.Members.Length);
    }

    [Test]
    public void PartyMemberList_several_members_updates_roster_without_chat_lines()
    {
        int chatBefore = CountChatLines();
        ApplyMemberListViaSession(SampleRoster(3));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(3, PartyPacketServices.LastMemberList.Members.Length);
        Assert.AreEqual("perf1bot0", PartyPacketServices.LastMemberList.Members[0].Name);
    }

    [Test]
    public void PartyMemberList_fallback_path_same_as_session()
    {
        int chatBefore = CountChatLines();
        ApplyMemberListFallbackOnly(SampleRoster(2));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(2, PartyPacketServices.LastMemberList.Members.Length);
    }

    [Test]
    public void PartyJoinResult_accept_produces_no_chat_or_system_lines()
    {
        int chatBefore = CountChatLines();
        int sysBefore = SystemLineCount();
        ApplyJoinResultViaSession(1);
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore, SystemLineCount());
    }

    [Test]
    public void PartyJoinResult_decline_shows_sysmsg_305_once_not_in_all_chat()
    {
        int chatBefore = CountChatLines();
        int sysBefore = SystemLineCount();
        string expected = InterludeSystemMsgFormat.Format(PartySystemMsgIds.DeclinedToJoinParty);
        ApplyJoinResultViaSession(0);
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore + 1, SystemLineCount());
        StringAssert.Contains("declined", LastSystemLineText());
        StringAssert.Contains(expected, LastSystemLineText());
    }

    [Test]
    public void PartyJoinResult_decline_fallback_path_matches_session()
    {
        int chatBefore = CountChatLines();
        ApplyJoinResultFallbackOnly(0);
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(1, SystemLineCount());
    }

    [TestCase(106)]
    [TestCase(107)]
    [TestCase(108)]
    public void Server_SystemMessage_party_ids_land_in_system_panel_with_player_name(int id)
    {
        const string name = "Zarathustra";
        int sysBefore = SystemLineCount();
        int chatBefore = CountChatLines();
        ApplyServerSystemMessage(id, name);
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore + 1, SystemLineCount());
        StringAssert.Contains(name, LastSystemLineText());
    }

    [Test]
    public void Normal_party_creature_say_appears_on_party_tab_not_system()
    {
        int partyBefore = CountChatLines(ChatType.PARTY);
        int allBefore = CountChatLines(ChatType.GENERAL);
        int sysBefore = SystemLineCount();
        ReceivePartyChatLine("Hero", "pull the next mob");
        Assert.AreEqual(partyBefore + 1, CountChatLines(ChatType.PARTY));
        Assert.AreEqual(allBefore, CountChatLines(ChatType.GENERAL));
        Assert.AreEqual(sysBefore, SystemLineCount());
        StringAssert.Contains("pull the next mob", TabVisibleText(ChatType.PARTY));
    }

    static string TabVisibleText(ChatType type)
    {
        foreach (ChatTab tab in MessagePacketServices.Chat._tabs)
        {
            if (tab.ChatType != type)
                continue;
            var labels = GetField(tab, "_labelArray") as DataLabel[];
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i].IsVisible() && !string.IsNullOrEmpty(labels[i].GetLabel().text))
                    return labels[i].GetLabel().text;
            }
        }
        return "";
    }

    [Test]
    public void Dev_spam_strings_would_have_hit_all_tab_on_old_behavior()
    {
        // Documents the regression guard: fake Party GENERAL lines are not produced anymore.
        ChatTypeData general = ChatTypes.GetById(0);
        var debugLine = new CreatureMessage("Party", "Party (2): a, b", general);
        MessagePacketServices.ApplyMessage(a => a.CreatureSay(debugLine));
        DrainQueue();
        Assert.Greater(CountChatLines(ChatType.GENERAL), 0, "CreatureSay(GENERAL) still reaches All — party apply must not use this path.");
        int afterSpam = CountChatLines();
        ApplyMemberListViaSession(SampleRoster(2));
        Assert.AreEqual(afterSpam, CountChatLines());
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, Priv);
        Assert.IsNotNull(f, target.GetType().Name + "." + name);
        f.SetValue(target, value);
    }

    static object GetField(object target, string name)
    {
        return target.GetType().GetField(name, Priv).GetValue(target);
    }
}