using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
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
    LocalizationCatalog _previousCatalog;
    MessagePacketApply _messageApply;
    IPanel _panel;
    PanelSettings _panelSettings;
    VisualElement _hudRoot;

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

        _previousCatalog = L10nRuntime.Catalog;
        L10nRuntime.Catalog = LocalizationCatalog.LoadFromResources(UnityLocalizationLog.Instance);

        BuildChatUi();
        NetChatFeed.Reset();

        _session = NetSession.CreateForCompositionRoot(NoOpZoneSessionClipAudio.Instance);
        _objects.Add(_session.gameObject);
        typeof(NetSession).GetMethod("Awake", Priv).Invoke(_session, null);
        SetField(_session, "_party", null);

        _partyApply = new PartyApplyService(null);
        SetField(_session, "_party", _partyApply);

        EnsureChatReadyForNetFeed();
        MessagePacketServices.Bind(messageApply: _messageApply, chat: _chat);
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

        PartyPacketServices.ApplyMemberList(new NetPartyMemberList
        {
            Members = Array.Empty<NetPartyMemberEntry>()
        });
        L10nRuntime.Catalog = _previousCatalog;

        if (_hudRoot != null)
            _hudRoot.RemoveFromHierarchy();
        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);
        _panel = null;
        _panelSettings = null;
        _hudRoot = null;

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
        _hudRoot = new VisualElement { name = "HudRoot" };
        _hudRoot.style.width = 400;
        _hudRoot.style.height = 400;
        AttachHudRoot(_hudRoot);

        _system = SystemMsgWindow.Ensure();
        _objects.Add(_system.gameObject);
        RunSystemMsgBuildWindow(_hudRoot);
        PinSystemMsgSingleton();

        _chat = rootGo.AddComponent<ChatWindow>();
        _chat._tabs = BuildTabs();
        InitL2Window(_chat, _hudRoot);
        typeof(ChatWindow).GetMethod("CreateTabs", Priv).Invoke(_chat, null);
        typeof(ChatWindow).GetProperty("Ready", Priv).SetValue(_chat, true);

        _messageApply = new MessagePacketApply(
            _chat,
            systemMessageUi: null,
            new PacketApplyQueue(new InlinePump()),
            TablePacketServices.SystemMessages,
            TablePacketServices.SkillNames);
        MessagePacketServices.Bind(messageApply: _messageApply, chat: _chat);
        EnsureChatReadyForNetFeed();
    }

    void RunSystemMsgBuildWindow(VisualElement root)
    {
        typeof(L2Window).GetMethod("EnsureAssetsLoaded", Priv | BindingFlags.Public)?.Invoke(_system, null);
        MethodInfo build = typeof(SystemMsgWindow).GetMethod("BuildWindow", Priv);
        Assert.IsNotNull(build, "SystemMsgWindow.BuildWindow");
        var routine = (IEnumerator)build.Invoke(_system, new object[] { root });
        while (routine != null && routine.MoveNext())
        {
        }

        Assert.IsTrue((bool)GetField(_system, "_ready"), "SystemMsgWindow must be ready after BuildWindow.");
        Assert.IsNotNull(GetField(_system, "_content"), "SystemMsgContent must be wired after BuildWindow.");
    }

    void PinSystemMsgSingleton()
    {
        FieldInfo instanceField = typeof(SystemMsgWindow).GetField("_instance", Static);
        Assert.IsNotNull(instanceField, "SystemMsgWindow._instance");
        instanceField.SetValue(null, _system);
        Assert.AreSame(_system, SystemMsgWindow.Ensure());
    }

    void EnsureChatReadyForNetFeed()
    {
        Assert.IsNotNull(_chat, "ChatWindow harness must exist before NetChatFeed.Flush.");
        PropertyInfo ready = typeof(ChatWindow).GetProperty("Ready", Priv);
        Assert.IsNotNull(ready, "ChatWindow.Ready");
        ready.SetValue(_chat, true);
        Assert.IsTrue(_chat.Ready, "ChatWindow.Ready must be true for zone system lines to leave NetChatFeed.");
        Assert.AreSame(_chat, MessagePacketServices.Chat,
            "NetChatFeed.Flush must target the harness ChatWindow, not a stale singleton.");
    }

    void AttachHudRoot(VisualElement root)
    {
        if (_panel == null)
        {
            Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            Assert.IsNotNull(panelType, "UI Toolkit Panel type not found.");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel not found.");
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme.tss must load.");
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = 640;
            _panel.visualTree.style.height = 480;
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
            if (sheet != null && !_panel.visualTree.styleSheets.Contains(sheet))
                _panel.visualTree.styleSheets.Add(sheet);
        }

        _panel.visualTree.Add(root);
        ForcePanelLayout();
    }

    void ForcePanelLayout()
    {
        if (_panel == null)
            return;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type panelType = _panel.GetType();
        MethodInfo applyStyles = panelType.GetMethod("ApplyStyles", flags, null, Type.EmptyTypes, null);
        MethodInfo validateLayout = panelType.GetMethod("ValidateLayout", flags, null, Type.EmptyTypes, null);
        if (applyStyles != null)
            applyStyles.Invoke(_panel, null);
        if (validateLayout != null)
            validateLayout.Invoke(_panel, null);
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

    int SystemLineCount()
    {
        DrainSystemMsgPanel();
        var lines = GetField(_system, "_lines") as List<Label>;
        return lines?.Count ?? 0;
    }

    string LastSystemLineText()
    {
        DrainSystemMsgPanel();
        var lines = GetField(_system, "_lines") as List<Label>;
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
        ApplyJoinResultViaSession(response);
    }

    void ApplyMemberListFallbackOnly(NetPartyMemberList list)
    {
        SetField(_session, "_party", null);
        ApplyMemberListViaSession(list);
    }

    void DrainQueue()
    {
        EnsureChatReadyForNetFeed();
        NetChatFeed.Flush();
        AssertNetChatFeedDrained();
        DrainSystemMsgPanel();
    }

    static void AssertNetChatFeedDrained()
    {
        FieldInfo pendingField = typeof(NetChatFeed).GetField("Pending", Static);
        Assert.IsNotNull(pendingField, "NetChatFeed.Pending");
        var pending = pendingField.GetValue(null) as System.Collections.IList;
        Assert.IsNotNull(pending);
        Assert.AreEqual(0, pending.Count,
            "NetChatFeed.Flush did not deliver buffered lines — check ChatWindow.Ready and MessagePacketServices.Chat binding.");
    }

    void DrainSystemMsgPanel()
    {
        PinSystemMsgSingleton();
        var pending = GetField(_system, "_pending") as List<string>;
        if (pending == null || pending.Count == 0)
            return;
        bool ready = (bool)GetField(_system, "_ready");
        var content = GetField(_system, "_content") as VisualElement;
        Assert.IsTrue(ready, "SystemMsgWindow must stay ready while draining pending lines.");
        Assert.IsNotNull(content, "SystemMsgContent must stay wired while draining pending lines.");
        MethodInfo appendNow = typeof(SystemMsgWindow).GetMethod("AppendLineNow", Priv);
        Assert.IsNotNull(appendNow, "SystemMsgWindow.AppendLineNow");
        var batch = pending.ToArray();
        pending.Clear();
        foreach (string line in batch)
            appendNow.Invoke(_system, new object[] { line });
    }

    void ApplyServerSystemMessage(int id, string playerName)
    {
        string line = InterludeSystemMsgFormat.Format(id, playerName);
        typeof(NetSession).GetMethod("ApplySystemMessage", Priv).Invoke(_session,
            new object[] { new SystemMessageNetMsg { Id = id, Text = line } });
        DrainQueue();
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
        int sysBefore = SystemLineCount();
        ApplyMemberListViaSession(SampleRoster(0));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore, SystemLineCount());
        Assert.AreEqual(0, PartyPacketServices.LastMemberList.Members.Length);
    }

    [Test]
    public void PartyMemberList_several_members_updates_roster_without_chat_lines()
    {
        int chatBefore = CountChatLines();
        int sysBefore = SystemLineCount();
        ApplyMemberListViaSession(SampleRoster(3));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore, SystemLineCount());
        Assert.AreEqual(3, PartyPacketServices.LastMemberList.Members.Length);
        Assert.AreEqual("perf1bot0", PartyPacketServices.LastMemberList.Members[0].Name);
    }

    [Test]
    public void PartyMemberList_fallback_path_same_as_session()
    {
        int chatBefore = CountChatLines();
        int sysBefore = SystemLineCount();
        ApplyMemberListFallbackOnly(SampleRoster(2));
        Assert.AreEqual(chatBefore, CountChatLines());
        Assert.AreEqual(sysBefore, SystemLineCount());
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
        string expected = InterludeSystemMsgFormat.Format(PartySystemMsgIds.DeclinedToJoinParty, "");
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