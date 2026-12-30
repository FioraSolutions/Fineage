using System.Collections;
using System.IO;
using System.Reflection;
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
    const float InterludeNativeScrollbarTextureWidthPx = 16f;
    const float InterludeChatWidthPx = 348f;
    const float InterludeChatHeightPx = 187f;
    const float ChatMinWidthPx = 348f;
    const float ChatMinHeightPx = 187f;
    const float ChatMaxWidthPx = 500f;
    const float ChatMaxHeightPx = 600f;
    const float ResizeSnapStepPx = 14.5f;
    const float ResizeSnapOffsetPx = 2f;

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

    /// <summary>
    /// IResolvedStyle does not expose overflow in Unity 6, and IStyle.overflow only returns the inline value.
    /// VisualElement.ShouldClip() is the engine's own computed check (computed overflow != visible).
    /// </summary>
    static bool ClipsOverflow(VisualElement e)
    {
        MethodInfo m = typeof(VisualElement).GetMethod("ShouldClip", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(m, "VisualElement.ShouldClip");
        return (bool)m.Invoke(e, null);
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
        StringAssert.Contains("left: 0", draggerBlock);
        StringAssert.Contains("margin-left: 0", draggerBlock);
        StringAssert.Contains("-unity-slice-top: 8", draggerBlock);
        StringAssert.Contains("-unity-slice-bottom: 8", draggerBlock);
        StringAssert.Contains("-unity-slice-left: 0", draggerBlock);
        StringAssert.Contains("-unity-slice-right: 0", draggerBlock);
        StringAssert.Contains("-unity-slice-scale: 1", draggerBlock);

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

        // #2930: the thumb is drawn at the native 16px texture width and clipped to the 14px column by
        // the drag-container, so its visible body matches the arrow buttons (see ScrollbarPartsWidth2930EditModeTests).
        VisualElement dragContainer = scroller.Q(className: "unity-base-slider__drag-container");
        Assert.IsNotNull(dragContainer);
        Assert.AreEqual(InterludeScrollerButtonWidthPx, lowButton.resolvedStyle.width, 0.51f);
        Assert.AreEqual(InterludeScrollerButtonWidthPx, dragContainer.resolvedStyle.width, 0.51f);
        Assert.IsTrue(ClipsOverflow(dragContainer), "drag-container clips the 16px thumb to the 14px column");
        Assert.AreEqual(InterludeNativeScrollbarTextureWidthPx, dragger.resolvedStyle.width, 0.51f);
        Assert.AreEqual(dragContainer.worldBound.xMin, dragger.worldBound.xMin, 0.01f);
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
    public IEnumerator Chat_opens_at_interlude_default_size_and_cannot_shrink_below_xdat_minimum()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        yield return WaitLayout(chat);

        Assert.AreEqual(InterludeChatWidthPx, chat.resolvedStyle.width, 0.51f);
        Assert.AreEqual(InterludeChatHeightPx, chat.resolvedStyle.height, 0.51f);

        AttachChatResizeManipulator(chat);
        float widthBefore = chat.resolvedStyle.width;
        float heightBefore = chat.resolvedStyle.height;
        Vector2 gripStart = chat.Q("ChatResizeGrip").worldBound.center;
        DragResizeGrip(chat, gripStart, gripStart + new Vector2(-60f, 40f));
        yield return WaitLayout(chat);

        Assert.GreaterOrEqual(chat.resolvedStyle.width, ChatMinWidthPx - 0.51f);
        Assert.GreaterOrEqual(chat.resolvedStyle.height, ChatMinHeightPx - 0.51f);
        Assert.AreEqual(widthBefore, chat.resolvedStyle.width, 1.01f, "width must not shrink below xdat minimum");
        Assert.AreEqual(heightBefore, chat.resolvedStyle.height, 2.01f, "height must not shrink below xdat minimum");
    }

    [UnityTest]
    public IEnumerator Chat_resize_grip_drag_grows_chat_stack_and_system_msg_from_top_right()
    {
        VisualElement root = Root();
        VisualElement chat = Instantiate(ChatUxml, "ChatWnd");
        VisualElement sys = Instantiate(SystemUxml, "SystemMsgWnd");
        root.Add(sys);
        ChatStackLayout.PlaceSystemMsg(root, sys, null);
        root.Add(chat);
        ChatStackLayout.PlaceChat(root, chat);
        AttachChatResizeManipulator(chat);
        yield return WaitLayout(chat);

        VisualElement stack = root.Q(ChatStackLayout.StackName);
        Assert.IsNotNull(stack);

        const float dragRightPx = 40f;
        const float dragUpPx = 30f;
        float leftBefore = chat.worldBound.xMin;
        float bottomBefore = chat.worldBound.yMax;
        float widthBefore = chat.resolvedStyle.width;
        float heightBefore = chat.resolvedStyle.height;

        Vector2 gripStart = chat.Q("ChatResizeGrip").worldBound.center;
        DragResizeGrip(chat, gripStart, gripStart + new Vector2(dragRightPx, -dragUpPx));
        ChatStackResizeSync.SyncFromChat(chat);
        yield return WaitLayout(chat, 16);

        float expectedHeight = SnapResizeHeight(heightBefore + dragUpPx);
        Assert.AreEqual(widthBefore + dragRightPx, chat.resolvedStyle.width, 1.01f, "chat width");
        Assert.AreEqual(expectedHeight, chat.resolvedStyle.height, 1.01f, "chat height (snap)");
        Assert.AreEqual(chat.resolvedStyle.width, stack.resolvedStyle.width, 1.01f, "stack width");
        Assert.AreEqual(chat.resolvedStyle.width, sys.resolvedStyle.width, 1.01f, "system msg width");
        Assert.AreEqual(leftBefore, chat.worldBound.xMin, 0.51f, "bottom-left anchor: left edge");
        Assert.AreEqual(bottomBefore, chat.worldBound.yMax, 0.51f, "bottom-left anchor: bottom edge");
    }

    static void AttachChatResizeManipulator(VisualElement chat)
    {
        VisualElement grip = chat.Q("ChatResizeGrip");
        Assert.IsNotNull(grip);
        grip.AddManipulator(new DiagonalResizeManipulator(
            grip,
            chat,
            ChatMinWidthPx,
            ChatMaxWidthPx,
            ChatMinHeightPx,
            ChatMaxHeightPx,
            ResizeSnapStepPx,
            ResizeSnapOffsetPx));
        chat.RegisterCallback<GeometryChangedEvent>(_ => ChatStackResizeSync.SyncFromChat(chat));
    }

    /// <summary>
    /// Pointer events pooled from an IMGUI Event do not recompute the element under the pointer, and a synthetic
    /// EditMode pointer has no cached element under it, so dispatch would fall back to the panel root and the grip
    /// manipulator would never see the drag. Assigning the grip as the event target delivers the event to it;
    /// capture, move and release still go through DiagonalResizeManipulator.
    /// </summary>
    static void DragResizeGrip(VisualElement chat, Vector2 startPanelPosition, Vector2 endPanelPosition)
    {
        VisualElement grip = chat.Q("ChatResizeGrip");

        var downImgui = new UnityEngine.Event
        {
            type = EventType.MouseDown,
            button = 0,
            mousePosition = startPanelPosition,
        };
        using (PointerDownEvent down = PointerDownEvent.GetPooled(downImgui))
        {
            down.target = grip;
            SendImmediate(grip, down);
        }

        var moveImgui = new UnityEngine.Event
        {
            type = EventType.MouseDrag,
            button = 0,
            mousePosition = endPanelPosition,
        };
        using (PointerMoveEvent move = PointerMoveEvent.GetPooled(moveImgui))
        {
            move.target = grip;
            SendImmediate(grip, move);
        }

        var upImgui = new UnityEngine.Event
        {
            type = EventType.MouseUp,
            button = 0,
            mousePosition = endPanelPosition,
        };
        using (PointerUpEvent up = PointerUpEvent.GetPooled(upImgui))
        {
            up.target = grip;
            SendImmediate(grip, up);
        }
    }

    /// <summary>Editor panels queue default SendEvent until the next update, which batchmode EditMode never runs.</summary>
    static void SendImmediate(VisualElement target, EventBase evt)
    {
        MethodInfo send = null;
        foreach (MethodInfo mi in typeof(VisualElement).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            ParameterInfo[] ps = mi.GetParameters();
            if (mi.Name == "SendEvent" && ps.Length == 2 && ps[0].ParameterType == typeof(EventBase))
                send = mi;
        }
        Assert.IsNotNull(send, "VisualElement.SendEvent(EventBase, DispatchMode)");
        System.Type modeType = send.GetParameters()[1].ParameterType;
        send.Invoke(target, new object[] { evt, System.Enum.Parse(modeType, "Immediate") });
    }

    static float SnapResizeHeight(float targetHeight)
    {
        float yDiff = Mathf.Clamp(targetHeight, ChatMinHeightPx, ChatMaxHeightPx);
        float snappedY = yDiff - yDiff % ResizeSnapStepPx;
        return snappedY + ResizeSnapOffsetPx;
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