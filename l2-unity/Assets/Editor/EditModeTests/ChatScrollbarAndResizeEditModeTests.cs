using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public sealed class ChatScrollbarAndResizeEditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";
    const string SystemUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/SystemMsgWindow.uxml";

    const float InterludeScrollerButtonWidthPx = 14f;

    GameObject _go;
    PanelSettings _settings;
    UIDocument _doc;

    [SetUp]
    public void SetUp()
    {
        _settings = ScriptableObject.CreateInstance<PanelSettings>();
        _settings.hideFlags = HideFlags.HideAndDontSave;
        _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        if (theme != null)
            _settings.themeStyleSheet = theme;
        _go = new GameObject("chat-scrollbar-resize-tests");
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
        Assert.IsNotNull(root);
        root.style.width = 1024;
        root.style.height = 768;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheet);
        Assert.IsNotNull(sheet);
        if (!root.styleSheets.Contains(sheet))
            root.styleSheets.Add(sheet);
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

    [Test]
    public void Shared_scrollbar_uss_matches_thumb_and_arrow_button_width()
    {
        string draggerBlock = ReadUssBlock(".l2-scroll-view .unity-base-slider__dragger,");
        StringAssert.Contains("width: 14px", draggerBlock);
        StringAssert.Contains("min-width: 14px", draggerBlock);
        StringAssert.Contains("-unity-slice-scale: 0", draggerBlock);

        string buttonBlock = ReadUssBlock(".l2-scroll-view .unity-scroller__low-button,");
        StringAssert.Contains("width: 14px", buttonBlock);
        StringAssert.Contains("-unity-slice-scale: 0", buttonBlock);
    }

    [UnityTest]
    public IEnumerator Vertical_scrollbar_thumb_resolved_width_matches_arrow_buttons()
    {
        VisualElement root = Root();
        var scrollView = new ScrollView(ScrollViewMode.Vertical) { style = { height = 120, width = 80 } };
        L2InterludeScrollView.ApplyLeftColumn(scrollView, alwaysVisible: true);
        scrollView.Add(new VisualElement { style = { height = 400 } });
        root.Add(scrollView);
        yield return WaitLayout(scrollView);

        Scroller scroller = scrollView.verticalScroller;
        Assert.IsNotNull(scroller);
        VisualElement lowButton = scroller.Q(className: "unity-scroller__low-button");
        VisualElement dragger = scroller.Q(className: "unity-base-slider__dragger");
        Assert.IsNotNull(lowButton);
        Assert.IsNotNull(dragger);

        Assert.AreEqual(InterludeScrollerButtonWidthPx, lowButton.resolvedStyle.width, 0.51f);
        Assert.AreEqual(InterludeScrollerButtonWidthPx, dragger.resolvedStyle.width, 0.51f);
        Assert.AreEqual(lowButton.resolvedStyle.width, dragger.resolvedStyle.width, 0.01f);
    }

    [UnityTest]
    public IEnumerator Chat_resize_grip_is_on_right_edge_not_left()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        yield return WaitLayout(chat);

        VisualElement grip = chat.Q("ChatResizeGrip");
        Assert.IsNotNull(grip);
        Rect gripRect = Rel(grip, chat);
        Rect chatRect = new Rect(0, 0, chat.worldBound.width, chat.worldBound.height);

        const float leftScrollColumnRightPx = 5f + L2InterludeScrollView.ScrollerWidthPx;
        Assert.Greater(gripRect.xMin, chatRect.width * 0.5f, "grip must be on the right half of the header");
        Assert.GreaterOrEqual(gripRect.xMax, chatRect.width - 4f, "grip must sit near the top-right corner");
        Assert.Greater(
            gripRect.xMin,
            leftScrollColumnRightPx,
            "grip must sit right of the left scrollbar column");
    }

    [UnityTest]
    public IEnumerator Chat_resize_updates_stack_and_system_message_width_within_bounds()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        VisualElement sys = Instantiate(SystemUxml, "SystemMsgWnd");
        root.Add(sys);
        ChatStackLayout.PlaceSystemMsg(root, sys, null);
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        yield return WaitLayout(chat);

        VisualElement stack = root.Q(ChatStackLayout.StackName);
        Assert.IsNotNull(stack);

        chat.style.width = 410f;
        chat.style.height = 260f;
        ChatStackResizeSync.SyncFromChat(chat);
        yield return WaitLayout(chat);

        Assert.AreEqual(410f, chat.resolvedStyle.width, 1.01f);
        Assert.AreEqual(410f, stack.resolvedStyle.width, 1.01f);
        Assert.AreEqual(410f, sys.resolvedStyle.width, 1.01f);

        chat.style.width = 280f;
        chat.style.height = 190f;
        ChatStackResizeSync.SyncFromChat(chat);
        yield return WaitLayout(chat);
        Assert.AreEqual(280f, stack.resolvedStyle.width, 1.01f);
        Assert.AreEqual(280f, sys.resolvedStyle.width, 1.01f);
    }

    static string ReadUssBlock(string marker)
    {
        string uss = File.ReadAllText(StyleSheet);
        int blockStart = uss.IndexOf(marker, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(blockStart, 0, $"USS block '{marker}' must exist.");
        int braceOpen = uss.IndexOf('{', blockStart);
        int blockEnd = uss.IndexOf('}', braceOpen);
        Assert.Greater(blockEnd, braceOpen);
        return uss.Substring(braceOpen, blockEnd - braceOpen + 1);
    }
}