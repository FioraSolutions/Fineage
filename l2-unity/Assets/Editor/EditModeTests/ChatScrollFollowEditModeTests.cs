using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

// FIN-499 / #2871: chat scroll jump / scrollbar desync. Layout-driven bottom following and bottom-aligned short log.
public sealed class ChatScrollFollowEditModeTests
{
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";
    const string LabelUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml";

    GameObject _go;
    PanelSettings _settings;
    UIDocument _doc;
    VisualElement _chat;
    ChatTab _all;
    ChatTab _trade;
    ChatWindow _window;

    [SetUp]
    public void SetUp()
    {
        _settings = ScriptableObject.CreateInstance<PanelSettings>();
        _settings.hideFlags = HideFlags.HideAndDontSave;
        _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        if (theme != null)
            _settings.themeStyleSheet = theme;
        _go = new GameObject("fin499-chat-scroll-panel");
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

    static IEnumerator WaitLayout(int frames = 12)
    {
        for (int i = 0; i < frames; i++)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(f, name);
        f.SetValue(target, value);
    }

    static object GetField(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(f, name);
        return f.GetValue(target);
    }

    static void CallScrollToBottomIfFollowing(ChatTab tab)
    {
        MethodInfo m = typeof(ChatTab).GetMethod("ScrollToBottomIfFollowing", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(m, "ScrollToBottomIfFollowing");
        m.Invoke(tab, null);
    }

    IEnumerator Build()
    {
        VisualElement root = _doc.rootVisualElement;
        Assert.IsNotNull(root, "UIDocument rootVisualElement is null in EditMode.");
        root.style.width = 1024;
        root.style.height = 768;
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ChatUxml);
        Assert.IsNotNull(asset, ChatUxml);
        _chat = asset.Instantiate().Q("ChatWnd");
        Assert.IsNotNull(_chat, "ChatWnd");
        _chat.RemoveFromHierarchy();
        root.Add(_chat);
        ChatStackLayout.PlaceChat(root, _chat);

        var labelAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LabelUxml);
        Assert.IsNotNull(labelAsset, LabelUxml);
        _all = new ChatTab();
        _trade = new ChatTab();
        SetField(_all, "_tabName", "All");
        SetField(_trade, "_tabName", "Trade");
        _all.SetMessageTemplate(labelAsset);
        _trade.SetMessageTemplate(labelAsset);
        _all.Initialize(_chat, _chat.Q("NormalChat"), _chat.Q("ChatTabCtrl_NormalChat"));
        _trade.Initialize(_chat, _chat.Q("TradeChat"), _chat.Q("ChatTabCtrl_TradeChat"));

        _window = _go.AddComponent<ChatWindow>();
        MessagePacketServices.Bind(chat: _window);
        _window._tabs = new List<ChatTab> { _all, _trade };
        Assert.IsTrue(_window.SwitchTab(_all));
        yield return WaitLayout();
    }

    static List<VisualElement> VisibleLines(ChatTab tab)
    {
        VisualElement content = tab.TabContainer.Q("Content");
        return content.Children().Where(c => c.resolvedStyle.display != DisplayStyle.None).ToList();
    }

    static void Append(ChatTab tab, int count, string prefix = "line")
    {
        for (int i = 0; i < count; i++)
            tab.ConcatMessage(prefix + " " + i);
    }

    static string State(ChatTab tab)
    {
        ScrollView sv = tab.ScrollView;
        List<VisualElement> lines = VisibleLines(tab);
        string s = "offset=" + sv.scrollOffset + " value=" + sv.verticalScroller.value + " high=" + sv.verticalScroller.highValue
            + " auto=" + tab.AutoScroll + " cc=" + sv.contentContainer.layout + " vp=" + sv.contentViewport.layout
            + " content=" + tab.TabContainer.Q("Content").layout + " lines=" + lines.Count;
        if (lines.Count > 0)
            s += " firstWorld=" + lines[0].worldBound + " lastWorld=" + lines[lines.Count - 1].worldBound + " vpWorld=" + sv.contentViewport.worldBound;
        return s;
    }

    // 1. Short log: bottom aligned, nothing to scroll.
    [UnityTest]
    public IEnumerator Short_log_is_bottom_aligned_and_not_scrollable()
    {
        yield return Build();
        Append(_all, 2, "short");
        yield return WaitLayout(20);

        ScrollView sv = _all.ScrollView;
        List<VisualElement> lines = VisibleLines(_all);
        Assert.AreEqual(2, lines.Count, State(_all));
        Rect vp = sv.contentViewport.worldBound;
        Assert.AreEqual(vp.yMax, lines[lines.Count - 1].worldBound.yMax, 1.01f, "short log must sit against the bottom of the viewport. " + State(_all));
        Assert.AreEqual(0f, sv.verticalScroller.highValue, 0.01f, "short log must not be scrollable. " + State(_all));
        Assert.AreEqual(0f, sv.scrollOffset.y, 0.01f, State(_all));
        Assert.AreEqual(0f, sv.verticalScroller.value, 0.01f, "thumb at rest. " + State(_all));

        Assert.AreEqual(0f, sv.contentContainer.resolvedStyle.flexGrow, 0.001f, "contentContainer must not stretch. " + State(_all));
        Assert.AreEqual(Justify.FlexStart, sv.contentContainer.resolvedStyle.justifyContent, "contentContainer must keep top-down flow. " + State(_all));
        VisualElement content = _all.TabContainer.Q("Content");
        Assert.AreEqual(Justify.FlexEnd, content.resolvedStyle.justifyContent, "inner Content bottom-aligns a short log.");
        Assert.AreEqual(sv.contentViewport.layout.height, content.layout.height, 1.01f, "inner Content is at least viewport tall. " + State(_all));
    }

    // 2. Long log: range equals lines - viewport; top reachable; bottom shows last line.
    [UnityTest]
    public IEnumerator Long_log_scroll_range_matches_lines_and_top_is_reachable()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);

        ScrollView sv = _all.ScrollView;
        List<VisualElement> lines = VisibleLines(_all);
        float linesHeight = lines[lines.Count - 1].layout.yMax - lines[0].layout.yMin;
        float viewportHeight = sv.contentViewport.layout.height;
        Assert.Greater(linesHeight, viewportHeight, "log must overflow. " + State(_all));
        Assert.AreEqual(linesHeight - viewportHeight, sv.verticalScroller.highValue, 1.01f, "scroll range must equal lines - viewport. " + State(_all));
        Assert.AreEqual(sv.contentContainer.layout.height - viewportHeight, sv.verticalScroller.highValue, 1.01f, State(_all));

        // Following: bottom shows the last line.
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "following long log must be at the bottom. " + State(_all));
        Assert.AreEqual(sv.contentViewport.worldBound.yMax, lines[lines.Count - 1].worldBound.yMax, 1.01f, "last line visible at bottom. " + State(_all));

        // Scroll to top: first line visible, not clipped above.
        sv.verticalScroller.value = 0f;
        yield return WaitLayout(6);
        Assert.AreEqual(0f, sv.scrollOffset.y, 0.01f, State(_all));
        Assert.GreaterOrEqual(lines[0].worldBound.yMin, sv.contentViewport.worldBound.yMin - 1f, "first line clipped above viewport at scroll 0. " + State(_all));
        Assert.AreEqual(sv.contentViewport.worldBound.yMin, lines[0].worldBound.yMin, 1.01f, "first line at viewport top at scroll 0. " + State(_all));
    }

    // 3. Player scrolled up: new message keeps the offset.
    [UnityTest]
    public IEnumerator Scrolled_up_new_message_keeps_offset()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);

        ScrollView sv = _all.ScrollView;
        sv.verticalScroller.value = 100f;
        yield return WaitLayout(6);
        Assert.IsFalse(_all.AutoScroll, "scrolling up must stop following. " + State(_all));
        float before = sv.scrollOffset.y;

        _all.ConcatMessage("new message while reading history");
        yield return WaitLayout(20);
        Assert.AreEqual(before, sv.scrollOffset.y, 0.51f, "offset must not move when the player scrolled up. " + State(_all));
        Assert.IsFalse(_all.AutoScroll, State(_all));
    }

    // 4. Following: append lands at bottom; viewport resize keeps bottom.
    [UnityTest]
    public IEnumerator Following_append_and_resize_keep_bottom()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);

        ScrollView sv = _all.ScrollView;
        Assert.IsTrue(_all.AutoScroll);
        Assert.Greater(sv.verticalScroller.highValue, 0f, State(_all));
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "append while following must end at bottom. " + State(_all));

        _all.ConcatMessage("one more");
        yield return WaitLayout(20);
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "next append while following must end at bottom. " + State(_all));

        _chat.style.height = 260f;
        yield return WaitLayout(20);
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "taller viewport keeps bottom while following. " + State(_all));

        _chat.style.height = 140f;
        yield return WaitLayout(20);
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "shorter viewport keeps bottom while following. " + State(_all));
        List<VisualElement> lines = VisibleLines(_all);
        Assert.AreEqual(sv.contentViewport.worldBound.yMax, lines[lines.Count - 1].worldBound.yMax, 1.01f, "last line visible after resize. " + State(_all));
    }

    // 5. Page hidden (display:none) then shown by tab switch: bottom if following, no jump to 0.
    [UnityTest]
    public IEnumerator Hidden_page_shown_by_tab_switch_ends_at_bottom_when_following()
    {
        yield return Build();
        Append(_all, 10);
        yield return WaitLayout(12);

        Assert.IsTrue(_window.SwitchTab(_trade));
        yield return WaitLayout(12);
        Append(_all, 40, "all while hidden");
        yield return WaitLayout(12);

        Assert.IsTrue(_window.SwitchTab(_all));
        yield return WaitLayout(20);

        ScrollView sv = _all.ScrollView;
        Assert.IsTrue(_all.AutoScroll, State(_all));
        Assert.Greater(sv.verticalScroller.highValue, 0f, "log must overflow. " + State(_all));
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, "shown page must land at bottom when following. " + State(_all));
        Assert.AreEqual(sv.verticalScroller.highValue, sv.verticalScroller.value, 1.01f, State(_all));
    }

    [UnityTest]
    public IEnumerator Hidden_page_scrolled_up_stays_scrolled_up_after_tab_switch()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);
        ScrollView sv = _all.ScrollView;
        sv.verticalScroller.value = 80f;
        yield return WaitLayout(6);
        Assert.IsFalse(_all.AutoScroll, State(_all));

        Assert.IsTrue(_window.SwitchTab(_trade));
        yield return WaitLayout(12);
        Assert.IsTrue(_window.SwitchTab(_all));
        yield return WaitLayout(20);

        Assert.IsFalse(_all.AutoScroll, State(_all));
        Assert.AreEqual(80f, sv.scrollOffset.y, 1.01f, "scrolled-up page must keep its position after revisit. " + State(_all));
    }

    // 6. Upward scroll disables following only once the value actually changed.
    [UnityTest]
    public IEnumerator Wheel_event_before_value_change_does_not_change_following_but_value_change_does()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);
        ScrollView sv = _all.ScrollView;
        Assert.IsTrue(_all.AutoScroll, State(_all));
        float bottom = sv.scrollOffset.y;

        // Wheel event raised while the value is still at the bottom (delta not applied yet).
        using (WheelEvent wheel = WheelEvent.GetPooled(new Vector3(0f, -3f, 0f), 0, 0, sv.worldBound.center, EventModifiers.None))
        {
            wheel.target = sv.contentViewport;
            sv.contentViewport.SendEvent(wheel);
        }
        Assert.AreEqual(bottom, sv.scrollOffset.y, 0.51f, "precondition: synthetic wheel did not move the scroll. " + State(_all));
        Assert.IsTrue(_all.AutoScroll, "following must not change before the scroll value changes. " + State(_all));

        sv.verticalScroller.value = bottom - 60f;
        Assert.IsFalse(_all.AutoScroll, "following stops once the value moved up. " + State(_all));

        sv.verticalScroller.value = sv.verticalScroller.highValue;
        Assert.IsTrue(_all.AutoScroll, "returning to the bottom resumes following. " + State(_all));
    }

    // Programmatic follow writes must not be read as a player scroll.
    [UnityTest]
    public IEnumerator Programmatic_follow_scroll_does_not_disable_autoscroll()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);
        ScrollView sv = _all.ScrollView;
        Assert.IsTrue(_all.AutoScroll, State(_all));

        // Move the offset away without going through the scroller value, then run the follow writer.
        sv.scrollOffset = new Vector2(0f, 50f);
        SetField(_all, "_autoscroll", true);
        int changes = 0;
        sv.verticalScroller.valueChanged += _ => changes++;
        CallScrollToBottomIfFollowing(_all);
        yield return WaitLayout(6);

        Assert.Greater(changes, 0, "precondition: the programmatic write changed the scroller value.");
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, State(_all));
        Assert.IsTrue(_all.AutoScroll, "programmatic follow scroll must keep autoscroll on. " + State(_all));

        // Content growth while following: range changes, follow keeps bottom and autoscroll.
        Append(_all, 5, "grow");
        yield return WaitLayout(20);
        Assert.IsTrue(_all.AutoScroll, State(_all));
        Assert.AreEqual(sv.verticalScroller.highValue, sv.scrollOffset.y, 1.01f, State(_all));
    }

    [UnityTest]
    public IEnumerator Programmatic_follow_from_middle_with_guard_keeps_autoscroll_even_if_target_not_bottom()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);
        ScrollView sv = _all.ScrollView;

        // Guard itself: while a follow write is in progress, valueChanged must not flip autoscroll.
        SetField(_all, "_autoscroll", true);
        SetField(_all, "_applyingFollowScroll", true);
        sv.verticalScroller.value = 30f;
        SetField(_all, "_applyingFollowScroll", false);
        Assert.IsTrue(_all.AutoScroll, "valueChanged during a programmatic follow write must be ignored.");

        sv.verticalScroller.value = 20f;
        Assert.IsFalse(_all.AutoScroll, "valueChanged outside a programmatic write is a player scroll.");
        yield return null;
    }

    // Scroll up stays scrolled up across later layout passes.
    [UnityTest]
    public IEnumerator Scroll_up_stays_scrolled_up_across_layout_and_resize()
    {
        yield return Build();
        Append(_all, 40);
        yield return WaitLayout(20);
        ScrollView sv = _all.ScrollView;
        sv.verticalScroller.value = 120f;
        yield return WaitLayout(6);
        Assert.IsFalse(_all.AutoScroll, State(_all));

        yield return WaitLayout(20);
        Assert.AreEqual(120f, sv.scrollOffset.y, 0.51f, "later layout passes must not snap back. " + State(_all));

        _chat.style.height = 240f;
        yield return WaitLayout(20);
        Assert.IsFalse(_all.AutoScroll, State(_all));
        Assert.AreEqual(120f, sv.scrollOffset.y, 0.51f, "resize must not snap a scrolled-up log to bottom. " + State(_all));

        _all.ConcatMessage("after resize");
        yield return WaitLayout(20);
        Assert.AreEqual(120f, sv.scrollOffset.y, 0.51f, "new message must not snap a scrolled-up log. " + State(_all));
    }
}
