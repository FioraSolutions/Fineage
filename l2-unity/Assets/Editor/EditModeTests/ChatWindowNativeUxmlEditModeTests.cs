using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public sealed class ChatWindowNativeUxmlEditModeTests
{
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";
    const string SystemUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/SystemMsgWindow.uxml";
    const string LabelUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml";
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChatDir = "Assets/Resources/Data/UI/_Elements/Game/Chat";
    const string ChatScripts = "Assets/Scripts/UI/Game/Chat";

    static readonly string[] Pages = { "NormalChat", "TradeChat", "PartyChat", "ClanChat", "AllyChat" };

    static VisualElement LoadChat()
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ChatUxml);
        Assert.IsNotNull(asset, "ChatWindow.uxml must load.");
        TemplateContainer tree = asset.Instantiate();
        VisualElement chat = tree.Q("ChatWnd");
        Assert.IsNotNull(chat, "ChatWnd root missing.");
        chat.RemoveFromHierarchy();
        return chat;
    }

    static VisualElement LoadSystem()
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(SystemUxml);
        Assert.IsNotNull(asset, "SystemMsgWindow.uxml must load.");
        TemplateContainer tree = asset.Instantiate();
        VisualElement sys = tree.Q("SystemMsgWnd");
        Assert.IsNotNull(sys, "SystemMsgWnd root missing.");
        sys.RemoveFromHierarchy();
        return sys;
    }

    [Test]
    public void ChatWindow_uxml_declares_native_interlude_hierarchy()
    {
        VisualElement chat = LoadChat();
        Assert.IsTrue(chat.ClassListContains("il-native-chat"));
        foreach (string name in new[]
                 {
                     "ChatFrame", "ChatWndHeadTex", "ChatResizeGrip", "ChatWndBody", "ChatWndBottomTex", "ChatWndBottomTex1",
                     "ChatPages", "ChatFilterBtn", "ChatWndBottom", "ChatTabRow", "MessengerBtn", "ChatTabCtrl",
                     "TabBackgroundTexture", "ChatInputRow", "PartyMatchingBtn", "LanguageTexture", "ChatEditBox", "ChatInputField"
                 })
        {
            Assert.IsNotNull(chat.Q(name), name + " missing from ChatWindow.uxml.");
        }

        VisualElement pages = chat.Q("ChatPages");
        foreach (string page in Pages)
        {
            VisualElement p = chat.Q(page);
            Assert.IsNotNull(p, page + " missing.");
            Assert.AreSame(pages, p.parent, page + " must be a child of ChatPages.");
            Assert.IsNotNull(p.Q<ScrollView>("ScrollView_" + page), "ScrollView_" + page + " missing.");
            Assert.IsNotNull(p.Q("Content"), page + " Content missing.");
        }

        // One ChatFilterBtn, child of ChatPages, after the five pages.
        List<VisualElement> filters = chat.Query<VisualElement>("ChatFilterBtn").ToList();
        Assert.AreEqual(1, filters.Count, "Exactly one ChatFilterBtn.");
        Assert.AreSame(pages, filters[0].parent);
        Assert.AreSame(filters[0], pages[pages.childCount - 1], "ChatFilterBtn must come after the five pages.");

        string[] headers = { "ChatTabCtrl_NormalChat", "ChatTabCtrl_TradeChat", "ChatTabCtrl_PartyChat", "ChatTabCtrl_ClanChat", "ChatTabCtrl_AllyChat" };
        string[] texts = { "All", "+Trade", "#Party", "@Clan", "$Alliance" };
        for (int i = 0; i < headers.Length; i++)
        {
            Button b = chat.Q<Button>(headers[i]);
            Assert.IsNotNull(b, headers[i] + " missing.");
            Assert.AreEqual(texts[i], b.text);
        }

        Assert.AreSame(chat.Q("ChatEditBox"), chat.Q("ChatInputField").parent);
        Assert.AreEqual(100, ChatWindow.ChatEditBoxMaxLength);
    }

    [Test]
    public void Chat_uxml_has_no_inline_styles_and_scripts_do_not_position_chrome()
    {
        foreach (string f in new[] { ChatUxml, SystemUxml, LabelUxml })
            Assert.IsFalse(File.ReadAllText(f).Contains("style=\""), f + " must not use inline style attributes.");

        foreach (string f in Directory.GetFiles(ChatScripts, "*.cs"))
        {
            string src = File.ReadAllText(f);
            string n = Path.GetFileName(f);
            Assert.IsFalse(src.Contains("InterludeWindowLayout.Apply("), n + " must not build chrome from InterludeWindowLayout.");
            Assert.IsFalse(src.Contains("ApplyInterludeChatChrome"), n + " must not contain ApplyInterludeChatChrome.");
            Assert.IsFalse(src.Contains("style.left"), n + " must not set style.left.");
            Assert.IsFalse(src.Contains("style.top"), n + " must not set style.top.");
            Assert.IsFalse(src.Contains("style.bottom"), n + " must not set style.bottom.");
            Assert.IsFalse(src.Contains("style.position"), n + " must not set style.position.");
            Assert.IsFalse(src.Contains("SyncDock"), n + " must not contain SyncDock.");
        }
    }

    [Test]
    public void Removed_chat_tab_templates_are_gone_and_unreferenced()
    {
        Assert.IsFalse(File.Exists(ChatDir + "/ChatTab.uxml"));
        Assert.IsFalse(File.Exists(ChatDir + "/ChatTabHeader.uxml"));
        foreach (string f in Directory.GetFiles(ChatScripts, "*.cs"))
            Assert.IsFalse(File.ReadAllText(f).Contains("Game/Chat/ChatTab\""), Path.GetFileName(f) + " still loads ChatTab.uxml.");
    }

    [Test]
    public void Chat_and_system_scroll_views_use_always_visible_left_column()
    {
        VisualElement chat = LoadChat();
        foreach (string page in Pages)
        {
            ScrollView sv = chat.Q<ScrollView>("ScrollView_" + page);
            Assert.AreEqual(ScrollerVisibility.AlwaysVisible, sv.verticalScrollerVisibility, page);
            Assert.IsTrue(sv.ClassListContains(L2InterludeScrollView.LeftColumnClass), page);
        }

        ScrollView sys = LoadSystem().Q<ScrollView>("SystemMsgList");
        Assert.IsNotNull(sys);
        Assert.AreEqual(ScrollerVisibility.AlwaysVisible, sys.verticalScrollerVisibility);

        var other = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyLeftColumn(other);
        Assert.AreEqual(ScrollerVisibility.Auto, other.verticalScrollerVisibility, "Other left-column windows keep Auto.");

        var chatScroll = new ScrollView(ScrollViewMode.Vertical);
        L2InterludeScrollView.ApplyLeftColumn(chatScroll, alwaysVisible: true);
        Assert.AreEqual(ScrollerVisibility.AlwaysVisible, chatScroll.verticalScrollerVisibility);
    }

    [Test]
    public void Uss_insets_follow_set_scroll_bar_position_and_disabled_thumb_selector()
    {
        string uss = File.ReadAllText(StyleSheet);
        StringAssert.Contains(".unity-scroller__slider .unity-base-slider__dragger", uss);
        Assert.IsFalse(uss.Contains(".unity-scroller__dragger"), "Use .unity-base-slider__dragger, not .unity-scroller__dragger.");

        int sysStart = uss.IndexOf(".il-native-sysmsg .l2-scroll-view--left-column .unity-scroller {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(sysStart, 0);
        string sysBlock = uss.Substring(sysStart, uss.IndexOf('}', sysStart) - sysStart);
        StringAssert.Contains("margin-left: 5px", sysBlock);
        Assert.IsFalse(sysBlock.Contains("margin-bottom"), "SystemMsgList must not get the chat 25 px bottom margin.");

        int vpStart = uss.IndexOf(".il-native-chat .l2-scroll-view .unity-scroll-view__content-viewport {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(vpStart, 0);
        string vpBlock = uss.Substring(vpStart, uss.IndexOf('}', vpStart) - vpStart);
        StringAssert.Contains("margin-top: 0", vpBlock);
    }

    [Test]
    public void Native_chat_uss_resource_paths_resolve_in_resources()
    {
        string uss = File.ReadAllText(StyleSheet);
        int start = uss.IndexOf("FIN-479: native Interlude ChatWnd", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "FIN-479 USS block missing.");
        string block = uss.Substring(start);
        var paths = new HashSet<string>();
        foreach (Match m in Regex.Matches(block, @"resource\('([^']+)'\)"))
            paths.Add(m.Groups[1].Value);
        Assert.Greater(paths.Count, 0, "Expected resource() paths in il-native-chat/sysmsg USS.");
        foreach (string path in paths)
        {
            Object asset = path.IndexOf("/Font/", System.StringComparison.Ordinal) >= 0
                ? Resources.Load<Font>(path)
                : Resources.Load<Texture2D>(path);
            Assert.IsNotNull(asset, "Resources.Load failed for USS path '" + path + "'.");
        }
    }

    [Test]
    public void ChatStack_orders_system_before_chat_regardless_of_init_order_and_is_not_duplicated()
    {
        // SystemMsgWnd first, then ChatWnd.
        var rootA = new VisualElement();
        VisualElement sysA = LoadSystem();
        rootA.Add(sysA);
        ChatStackLayout.PlaceSystemMsg(rootA, sysA, null);
        VisualElement chatA = LoadChat();
        rootA.Add(chatA);
        ChatStackLayout.PlaceChat(rootA, chatA);
        AssertStack(rootA, sysA, chatA);

        // ChatWnd first, then SystemMsgWnd.
        var rootB = new VisualElement();
        VisualElement chatB = LoadChat();
        rootB.Add(chatB);
        ChatStackLayout.PlaceChat(rootB, chatB);
        VisualElement sysB = LoadSystem();
        rootB.Add(sysB);
        ChatStackLayout.PlaceSystemMsg(rootB, sysB, chatB);
        AssertStack(rootB, sysB, chatB);

        // Rebuild: placing again must reuse the same stack.
        ChatStackLayout.PlaceChat(rootB, chatB);
        ChatStackLayout.PlaceSystemMsg(rootB, sysB, chatB);
        Assert.AreEqual(1, rootB.Query<VisualElement>(ChatStackLayout.StackName).ToList().Count, "Rebuild must not create a second ChatStack.");
        AssertStack(rootB, sysB, chatB);

        // Replacing ChatWnd on rebuild must drop the previous instance from the stack.
        VisualElement chatReplacement = LoadChat();
        rootB.Add(chatReplacement);
        ChatStackLayout.PlaceChat(rootB, chatReplacement);
        Assert.AreEqual(1, rootB.Query<VisualElement>("ChatWnd").ToList().Count, "Stale ChatWnd must be removed.");
        Assert.AreSame(chatReplacement, rootB.Q("ChatWnd"));
        AssertStack(rootB, sysB, chatReplacement);
    }

    static void AssertStack(VisualElement root, VisualElement sys, VisualElement chat)
    {
        List<VisualElement> stacks = root.Query<VisualElement>(ChatStackLayout.StackName).ToList();
        Assert.AreEqual(1, stacks.Count);
        VisualElement stack = stacks[0];
        Assert.AreSame(stack, root[0], "Stack takes the sibling slot ChatWnd had.");
        Assert.AreSame(stack, sys.parent);
        Assert.AreSame(stack, chat.parent);
        Assert.Less(stack.IndexOf(sys), stack.IndexOf(chat), "SystemMsgWnd must precede ChatWnd.");
    }
}

public sealed class ChatWindowNativeLayoutEditModeTests
{
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";
    const string SystemUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/SystemMsgWindow.uxml";
    const string LabelUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml";
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    GameObject _go;
    PanelSettings _settings;
    UIDocument _doc;

    [SetUp]
    public void SetUp()
    {
        _settings = ScriptableObject.CreateInstance<PanelSettings>();
        _settings.hideFlags = HideFlags.HideAndDontSave;
        _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        if (theme != null)
            _settings.themeStyleSheet = theme;
        _go = new GameObject("fin479-panel");
        _go.hideFlags = HideFlags.HideAndDontSave;
        _doc = _go.AddComponent<UIDocument>();
        _doc.panelSettings = _settings;
    }

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
        if (_settings != null)
            Object.DestroyImmediate(_settings);
    }

    VisualElement Root()
    {
        VisualElement root = _doc.rootVisualElement;
        Assert.IsNotNull(root, "UIDocument rootVisualElement is null in EditMode.");
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheet);
        Assert.IsNotNull(sheet, "L2StyleSheet.uss must load for native chat layout tests.");
        if (!root.styleSheets.Contains(sheet))
            root.styleSheets.Add(sheet);
        root.style.width = 1024;
        root.style.height = 768;
        return root;
    }

    static VisualElement Instantiate(string path, string rootName)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
        Assert.IsNotNull(asset, path);
        VisualElement e = asset.Instantiate().Q(rootName);
        Assert.IsNotNull(e, rootName);
        e.RemoveFromHierarchy();
        return e;
    }

    static IEnumerator WaitLayout(VisualElement e, int frames = 12)
    {
        for (int i = 0; i < frames; i++)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
    }

    static Rect Rel(VisualElement e, VisualElement origin)
    {
        Rect a = e.worldBound;
        Rect o = origin.worldBound;
        return new Rect(a.x - o.x, a.y - o.y, a.width, a.height);
    }

    static void AssertSpan(string name, Rect r, float x0, float x1, float y0, float y1, float tolerance = 0.1f)
    {
        Assert.AreEqual(x0, r.xMin, tolerance, name + " left " + r);
        Assert.AreEqual(x1, r.xMax, tolerance, name + " right " + r);
        Assert.AreEqual(y0, r.yMin, tolerance, name + " top " + r);
        Assert.AreEqual(y1, r.yMax, tolerance, name + " bottom " + r);
    }

    static void ApplyProductionChatScrollSetup(VisualElement chat)
    {
        foreach (string page in new[] { "NormalChat", "TradeChat", "PartyChat", "ClanChat", "AllyChat" })
        {
            ScrollView sv = chat.Q<ScrollView>("ScrollView_" + page);
            if (sv != null)
                L2InterludeScrollView.ApplyLeftColumn(sv, alwaysVisible: true);
        }
    }

    [UnityTest]
    public IEnumerator ChatWnd_resolved_layout_matches_xdat_at_348x187()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        ApplyProductionChatScrollSetup(chat);
        yield return WaitLayout(chat);

        Rect c = chat.worldBound;
        Assert.AreEqual(348f, c.width, 0.1f, "ChatWnd width");
        Assert.AreEqual(187f, c.height, 0.1f, "ChatWnd height");
        Assert.AreEqual(0f, c.xMin, 0.1f, "ChatWnd left");
        Assert.AreEqual(768f, c.yMax, 0.1f, "ChatWnd bottom");

        ScrollView sv = chat.Q<ScrollView>("ScrollView_NormalChat");
        Rect scroller = Rel(sv.verticalScroller, chat);
        Assert.AreEqual(5f, scroller.xMin, 0.1f, "scroller left " + scroller);
        Assert.AreEqual(14f, scroller.width, 0.1f, "scroller width " + scroller);
        Assert.AreEqual(10f, scroller.yMin, 0.1f, "scroller top " + scroller);
        Assert.AreEqual(116f, scroller.yMax, 0.1f, "scroller bottom " + scroller);

        Rect viewport = Rel(sv.contentViewport, chat);
        Assert.AreEqual(0f, viewport.yMin, 0.1f, "text viewport top " + viewport);
        Assert.AreEqual(141f, viewport.yMax, 0.1f, "text viewport bottom " + viewport);

        AssertSpan("ChatFilterBtn", Rel(chat.Q("ChatFilterBtn"), chat), 5, 20, 121, 136);
        AssertSpan("ChatTabCtrl", Rel(chat.Q("ChatTabCtrl"), chat), 23, 343, 141, 164);
        AssertSpan("MessengerBtn", Rel(chat.Q("MessengerBtn"), chat), 5, 20, 148, 163);
        AssertSpan("ChatEditBox", Rel(chat.Q("ChatEditBox"), chat), 39, 342, 165, 181);
        AssertSpan("PartyMatchingBtn", Rel(chat.Q("PartyMatchingBtn"), chat), 5, 20, 167, 182);
        AssertSpan("LanguageTexture", Rel(chat.Q("LanguageTexture"), chat), 24, 39, 167, 182);
        Assert.AreNotEqual(DisplayStyle.None, chat.Q("PartyMatchingBtn").resolvedStyle.display);

        // Short and wrapped lines share one left edge, right of the scrollbar column (x >= 19).
        VisualElement content = chat.Q("NormalChat").Q("Content");
        var labelAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LabelUxml);
        Label shortLine = labelAsset.Instantiate().Q<Label>("Text");
        shortLine.RemoveFromHierarchy();
        shortLine.text = "hhghjfghfj: a";
        Label wrapped = labelAsset.Instantiate().Q<Label>("Text");
        wrapped.RemoveFromHierarchy();
        wrapped.text = "SomePlayer: " + string.Join(" ", Enumerable.Repeat("авыавыавыавы", 12));
        content.Add(shortLine);
        content.Add(wrapped);
        yield return WaitLayout(chat);

        float shortLeft = Rel(shortLine, chat).xMin + shortLine.resolvedStyle.paddingLeft;
        float wrappedLeft = Rel(wrapped, chat).xMin + wrapped.resolvedStyle.paddingLeft;
        Assert.AreEqual(shortLeft, wrappedLeft, 0.51f, "short and wrapped lines share the text left edge");
        Assert.GreaterOrEqual(shortLeft, 5f + 14f, "text starts right of the scrollbar column");
        Assert.Greater(Rel(wrapped, chat).height, Rel(shortLine, chat).height + 2f, "wrapped message must wrap");
    }

    [UnityTest]
    public IEnumerator Chat_tab_buttons_match_xdat_geometry_at_348x187()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        ApplyProductionChatScrollSetup(chat);
        yield return WaitLayout(chat);

        string[] headers =
        {
            "ChatTabCtrl_NormalChat", "ChatTabCtrl_TradeChat", "ChatTabCtrl_PartyChat", "ChatTabCtrl_ClanChat",
            "ChatTabCtrl_AllyChat"
        };
        for (int i = 0; i < headers.Length; i++)
        {
            Rect r = Rel(chat.Q(headers[i]), chat);
            Assert.AreEqual(23f + 64f * i, r.xMin, 0.1f, headers[i] + " left " + r);
            Assert.AreEqual(23f + 64f * (i + 1), r.xMax, 0.1f, headers[i] + " right " + r);
            Assert.AreEqual(141f, r.yMin, 0.1f, headers[i] + " top " + r);
            Assert.AreEqual(164f, r.yMax, 0.1f, headers[i] + " bottom " + r);
            Assert.AreEqual(64f, r.width, 0.1f, headers[i] + " width " + r);
            Assert.AreEqual(23f, r.height, 0.1f, headers[i] + " height " + r);
        }
    }

    [UnityTest]
    public IEnumerator SystemMsgWnd_gap_is_5px_and_hidden_system_leaves_no_gap()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        VisualElement sys = Instantiate(SystemUxml, "SystemMsgWnd");
        root.Add(sys);
        ChatStackLayout.PlaceSystemMsg(root, sys, null);
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);

        sys.style.display = DisplayStyle.Flex;
        sys.style.height = 125f;
        yield return WaitLayout(chat);

        Assert.AreEqual(chat.worldBound.yMin - 5f, sys.worldBound.yMax, 1.01f, "SystemMsgWnd bottom = ChatWnd top - 5");
        Assert.AreEqual(chat.worldBound.xMin, sys.worldBound.xMin, 1.01f);
        Assert.AreEqual(125f, sys.worldBound.height, 1.01f);

        ScrollView list = sys.Q<ScrollView>("SystemMsgList");
        Assert.AreEqual(5f, Rel(list.verticalScroller, sys).xMin, 1.01f, "SystemMsgList scroller left inset");

        VisualElement stack = root.Q(ChatStackLayout.StackName);
        sys.style.display = DisplayStyle.None;
        yield return WaitLayout(chat);
        Assert.AreEqual(chat.worldBound.height, stack.worldBound.height, 1.01f, "hidden SystemMsgWnd leaves no gap");
        Assert.AreEqual(768f, chat.worldBound.yMax, 1.01f);
    }

    [UnityTest]
    public IEnumerator Notification_buttons_sit_5px_above_top_visible_pane()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        VisualElement sys = Instantiate(SystemUxml, "SystemMsgWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        root.Add(sys);
        ChatStackLayout.PlaceSystemMsg(root, sys, chat);

        var hostGo = new GameObject("fin479-notify");
        hostGo.hideFlags = HideFlags.HideAndDontSave;
        var buttons = hostGo.AddComponent<HudNotificationButtons>();
        try
        {
            buttons.Attach(root);
            buttons.DockAboveChat(chat);
            buttons.SetSystemMsgAnchor(sys);
            buttons.ShowQuestionMark(1);
            buttons.ShowQuestMark(1);
            var sync = typeof(HudNotificationButtons).GetMethod("SyncDock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(sync, "HudNotificationButtons.SyncDock");

            sys.style.display = DisplayStyle.Flex;
            sys.style.height = 125f;
            yield return WaitLayout(chat);
            sync.Invoke(buttons, null);
            yield return WaitLayout(chat);
            AssertButtonsAbove(root, sys, "SystemMsgWnd shown");

            sys.style.display = DisplayStyle.None;
            yield return WaitLayout(chat);
            sync.Invoke(buttons, null);
            yield return WaitLayout(chat);
            AssertButtonsAbove(root, chat, "SystemMsgWnd hidden");
        }
        finally
        {
            Object.DestroyImmediate(hostGo);
        }
    }

    static void AssertButtonsAbove(VisualElement root, VisualElement pane, string state)
    {
        foreach (string name in new[] { HudNotificationButtons.TutorialWindow, HudNotificationButtons.QuestWindow })
        {
            VisualElement b = root.Q(name);
            Assert.IsNotNull(b, name + " missing");
            float bottom = b.worldBound.yMax;
            Assert.AreEqual(pane.worldBound.yMin - 5f, bottom, 1.01f,
                name + " bottom must be 5 px above " + state + " pane top; button=" + b.worldBound + " pane=" + pane.worldBound);
        }
    }

    [UnityTest]
    public IEnumerator Tab_that_received_messages_while_hidden_scrolls_to_bottom_after_switch()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);

        var labelAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LabelUxml);
        var all = new ChatTab();
        var trade = new ChatTab();
        SetField(all, "_tabName", "All");
        SetField(trade, "_tabName", "Trade");
        all.SetMessageTemplate(labelAsset);
        trade.SetMessageTemplate(labelAsset);
        all.Initialize(chat, chat.Q("NormalChat"), chat.Q("ChatTabCtrl_NormalChat"));
        trade.Initialize(chat, chat.Q("TradeChat"), chat.Q("ChatTabCtrl_TradeChat"));

        var window = _go.AddComponent<ChatWindow>();
        MessagePacketServices.Bind(chat: window);
        window._tabs = new List<ChatTab> { all, trade };
        Assert.IsTrue(window.SwitchTab(all));
        yield return WaitLayout(chat);

        // Trade page is hidden while it receives a long log.
        for (int i = 0; i < 60; i++)
            trade.ConcatMessage("trade line " + i + " " + string.Join(" ", Enumerable.Repeat("wrapped", 6)));
        yield return WaitLayout(chat);

        Assert.IsTrue(window.SwitchTab(trade));
        yield return WaitLayout(chat, 20);

        Scroller scroller = trade.Scroller;
        Assert.Greater(scroller.highValue, 0f, "trade log must overflow");
        Assert.AreEqual(scroller.highValue, scroller.value, 1.01f, "hidden tab must land at the bottom after switching");
    }

    [UnityTest]
    public IEnumerator Tab_at_bottom_then_hidden_then_reopened_follows_new_messages_to_bottom()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);

        var labelAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LabelUxml);
        var all = new ChatTab();
        var trade = new ChatTab();
        SetField(all, "_tabName", "All");
        SetField(trade, "_tabName", "Trade");
        all.SetMessageTemplate(labelAsset);
        trade.SetMessageTemplate(labelAsset);
        all.Initialize(chat, chat.Q("NormalChat"), chat.Q("ChatTabCtrl_NormalChat"));
        trade.Initialize(chat, chat.Q("TradeChat"), chat.Q("ChatTabCtrl_TradeChat"));

        var window = _go.AddComponent<ChatWindow>();
        MessagePacketServices.Bind(chat: window);
        window._tabs = new List<ChatTab> { all, trade };

        Assert.IsTrue(window.SwitchTab(trade));
        for (int i = 0; i < 40; i++)
            trade.ConcatMessage("trade visible " + i);
        yield return WaitLayout(chat, 20);
        Assert.AreEqual(trade.Scroller.highValue, trade.Scroller.value, 1.01f, "trade tab must start at bottom while visible");

        Assert.IsTrue(window.SwitchTab(all));
        yield return WaitLayout(chat);
        for (int i = 0; i < 25; i++)
            trade.ConcatMessage("trade while hidden " + i + " " + string.Join(" ", Enumerable.Repeat("wrap", 5)));
        yield return WaitLayout(chat);

        Assert.IsTrue(window.SwitchTab(trade));
        yield return WaitLayout(chat, 20);

        Scroller scroller = trade.Scroller;
        Assert.Greater(scroller.highValue, 0f, "trade log must overflow after revisit");
        Assert.AreEqual(scroller.highValue, scroller.value, 1.01f, "reopened tab must scroll to bottom when following");
    }

    static void SetField(object target, string name, object value)
    {
        var f = target.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.IsNotNull(f, name);
        f.SetValue(target, value);
    }
}
