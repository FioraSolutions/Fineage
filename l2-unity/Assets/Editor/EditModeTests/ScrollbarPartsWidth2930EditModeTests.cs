using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2930: scrollbar track and thumb must show the same 14px body as the up/down arrow buttons.
/// The arrow buttons draw texture columns 0..13 1:1 (their right 2px slice collapses at slice-scale 0);
/// the track and thumb are drawn at the native 16px and columns 14..15 are clipped by the 14px drag-container.
/// Verified both by resolved layout and by pixels rendered into a panel RenderTexture.
/// </summary>
public sealed class ScrollbarPartsWidth2930EditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string InventoryTabUxml = "Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryTab.uxml";
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";

    const int PanelWidth = 1024;
    const int PanelHeight = 768;
    const float ColumnPx = 14f;
    const float NativeTexturePx = 16f;

    GameObject _go;
    PanelSettings _settings;
    UIDocument _doc;
    RenderTexture _rt;

    [SetUp]
    public void SetUp()
    {
        _rt = new RenderTexture(PanelWidth, PanelHeight, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
        _rt.Create();
        _settings = ScriptableObject.CreateInstance<PanelSettings>();
        _settings.hideFlags = HideFlags.HideAndDontSave;
        _settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        _settings.scale = 1f;
        _settings.targetTexture = _rt;
        _settings.clearColor = true;
        _settings.colorClearValue = Color.magenta;
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        if (theme != null)
            _settings.themeStyleSheet = theme;
        _go = new GameObject("scrollbar-2930-tests");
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
        if (_rt != null)
        {
            _rt.Release();
            Object.DestroyImmediate(_rt);
        }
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
        root.style.width = PanelWidth;
        root.style.height = PanelHeight;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheet);
        Assert.IsNotNull(sheet);
        if (!root.styleSheets.Contains(sheet))
            root.styleSheets.Add(sheet);
        return root;
    }

    static IEnumerator WaitLayout()
    {
        for (int i = 0; i < 30; i++)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
    }

    static VisualElement Place(VisualElement root, VisualElement e, float left, float top)
    {
        e.style.position = Position.Absolute;
        e.style.left = left;
        e.style.top = top;
        root.Add(e);
        return e;
    }

    ScrollView BuildInventory(VisualElement root)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(InventoryTabUxml);
        Assert.IsNotNull(asset, InventoryTabUxml);
        VisualElement tab = asset.Instantiate();
        tab.style.width = 236;
        tab.style.height = 300;
        Place(root, tab, 300, 50);
        ScrollView sv = tab.Q<ScrollView>("ScrollView");
        Assert.IsNotNull(sv, "InventoryTab ScrollView");
        VisualElement content = sv.Q("Content") ?? sv.contentContainer;
        for (int i = 0; i < 80; i++)
            content.Add(new VisualElement { style = { width = 32, height = 32 } });
        return sv;
    }

    ScrollView BuildChat(VisualElement root)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ChatUxml);
        Assert.IsNotNull(asset, ChatUxml);
        VisualElement chat = asset.Instantiate();
        Place(root, chat, 650, 50);
        ScrollView sv = chat.Q<ScrollView>("ScrollView_NormalChat");
        Assert.IsNotNull(sv, "ChatWnd ScrollView_NormalChat");
        for (int i = 0; i < 60; i++)
            sv.Add(new Label("chat line " + i));
        return sv;
    }

    static VisualElement Part(Scroller scroller, string className)
    {
        VisualElement e = scroller.Q(className: className);
        Assert.IsNotNull(e, className);
        return e;
    }

    static void AssertLayout(ScrollView sv, string who)
    {
        Scroller scroller = sv.verticalScroller;
        Assert.IsNotNull(scroller, who);
        VisualElement low = Part(scroller, "unity-scroller__low-button");
        VisualElement high = Part(scroller, "unity-scroller__high-button");
        VisualElement drag = Part(scroller, "unity-base-slider__drag-container");
        VisualElement tracker = Part(scroller, "unity-base-slider__tracker");
        VisualElement dragger = Part(scroller, "unity-base-slider__dragger");
        VisualElement border = Part(scroller, "unity-base-slider__dragger-border");

        Assert.AreEqual(ColumnPx, low.resolvedStyle.width, 0.01f, who + " low button width");
        Assert.AreEqual(ColumnPx, high.resolvedStyle.width, 0.01f, who + " high button width");
        Assert.AreEqual(ColumnPx, drag.resolvedStyle.width, 0.01f, who + " drag-container width");
        Assert.IsTrue(ClipsOverflow(drag), who + " drag-container clips the native 16px track/thumb");

        Assert.AreEqual(low.worldBound.xMin, drag.worldBound.xMin, 0.01f, who + " drag-container left == button left");
        Assert.AreEqual(low.worldBound.xMax, drag.worldBound.xMax, 0.01f, who + " drag-container right == button right");
        Assert.AreEqual(high.worldBound.xMin, drag.worldBound.xMin, 0.01f, who + " drag-container left == down button left");
        Assert.AreEqual(high.worldBound.xMax, drag.worldBound.xMax, 0.01f, who + " drag-container right == down button right");

        foreach (VisualElement part in new[] { tracker, dragger })
        {
            Assert.AreEqual(NativeTexturePx, part.resolvedStyle.width, 0.01f, who + " " + part.name + " native width");
            Assert.AreEqual(drag.worldBound.xMin, part.worldBound.xMin, 0.01f, who + " " + part.name + " left == drag-container left");
        }
        Assert.Greater(dragger.resolvedStyle.height, 0f, who + " thumb visible");

        // The default runtime theme hides the dragger border (display: none), so it paints nothing and
        // has no resolved box; when a theme shows it, it must follow the same native 16px rule.
        if (border.resolvedStyle.display == DisplayStyle.None)
            Assert.AreEqual(0f, border.resolvedStyle.width, 0.01f, who + " hidden dragger-border");
        else
        {
            Assert.AreEqual(NativeTexturePx, border.resolvedStyle.width, 0.01f, who + " dragger-border native width");
            Assert.AreEqual(drag.worldBound.xMin, border.worldBound.xMin, 0.01f, who + " dragger-border left");
        }
    }

    Texture2D Capture()
    {
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = _rt;
        var tex = new Texture2D(PanelWidth, PanelHeight, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, PanelWidth, PanelHeight), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        return tex;
    }

    // Panel y grows downward; texture rows grow upward.
    static Color32 Pixel(Texture2D tex, int x, int y) => tex.GetPixel(x, PanelHeight - 1 - y);

    static bool Same(Color32 a, Color32 b, int tol = 6) =>
        Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;

    /// <summary>Painted [left, right] pixel columns of one row, relative to the part's background sampled 3px left of x0.</summary>
    static void PaintedSpan(Texture2D tex, int rowY, int x0, out int left, out int right)
    {
        Color32 bg = Pixel(tex, x0 - 3, rowY);
        left = -1;
        right = -1;
        for (int x = x0 - 2; x <= x0 + (int)NativeTexturePx + 3; x++)
        {
            if (Same(Pixel(tex, x, rowY), bg))
                continue;
            if (left < 0)
                left = x;
            right = x;
        }
        Assert.GreaterOrEqual(left, 0, "row " + rowY + " has no painted pixels");
    }

    static void AssertPixels(Texture2D tex, ScrollView sv, string who)
    {
        Scroller scroller = sv.verticalScroller;
        VisualElement low = Part(scroller, "unity-scroller__low-button");
        VisualElement high = Part(scroller, "unity-scroller__high-button");
        VisualElement tracker = Part(scroller, "unity-base-slider__tracker");
        VisualElement dragger = Part(scroller, "unity-base-slider__dragger");

        int x0 = Mathf.RoundToInt(low.worldBound.xMin);
        int lowRow = Mathf.RoundToInt(low.worldBound.yMin) + 3;
        int highRow = Mathf.RoundToInt(high.worldBound.yMin) + 3;
        int thumbRow = Mathf.RoundToInt(dragger.worldBound.yMin) + 3;
        int trackRow = Mathf.RoundToInt((dragger.worldBound.yMax + tracker.worldBound.yMax) * 0.5f);
        Assert.Greater(tracker.worldBound.yMax - dragger.worldBound.yMax, 4f, who + " track visible below thumb");

        PaintedSpan(tex, lowRow, x0, out int bl, out int br);
        PaintedSpan(tex, highRow, x0, out int hl, out int hr);
        PaintedSpan(tex, thumbRow, x0, out int tl, out int tr);
        PaintedSpan(tex, trackRow, x0, out int kl, out int kr);
        string spans = string.Format("{0} painted columns: up {1}..{2}, down {3}..{4}, thumb {5}..{6}, track {7}..{8} (x0={9})",
            who, bl, br, hl, hr, tl, tr, kl, kr, x0);
        Debug.Log("SCROLLBAR2930 " + spans);

        Assert.AreEqual(x0, bl, spans);
        Assert.AreEqual(x0 + (int)ColumnPx - 1, br, spans + " up button paints the 14px body");
        Assert.AreEqual(bl, hl, spans);
        Assert.AreEqual(br, hr, spans);
        Assert.AreEqual(bl, tl, spans + " thumb left edge");
        Assert.AreEqual(br, tr, spans + " thumb right edge == button right edge");
        Assert.AreEqual(bl, kl, spans + " track left edge");
        Assert.AreEqual(br, kr, spans + " track right edge == button right edge");
    }

    [UnityTest]
    public IEnumerator Inventory_scrollbar_track_thumb_and_buttons_share_one_14px_body()
    {
        VisualElement root = Root();
        ScrollView inv = BuildInventory(root);
        yield return WaitLayout();
        AssertLayout(inv, "InventoryWnd");
        Texture2D tex = Capture();
        try { AssertPixels(tex, inv, "InventoryWnd"); }
        finally { Object.DestroyImmediate(tex); }
    }

    [UnityTest]
    public IEnumerator Chat_scrollbar_track_thumb_and_buttons_share_one_14px_body()
    {
        VisualElement root = Root();
        ScrollView chat = BuildChat(root);
        yield return WaitLayout();
        AssertLayout(chat, "ChatWnd");
        Texture2D tex = Capture();
        try { AssertPixels(tex, chat, "ChatWnd"); }
        finally { Object.DestroyImmediate(tex); }
    }

    [UnityTest]
    public IEnumerator Horizontal_scroller_inside_shared_scroll_view_keeps_its_length()
    {
        VisualElement root = Root();
        var sv = new ScrollView(ScrollViewMode.VerticalAndHorizontal) { style = { height = 100, width = 200 } };
        sv.AddToClassList("l2-scroll-view");
        sv.horizontalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        sv.Add(new VisualElement { style = { height = 600, width = 900 } });
        Place(root, sv, 100, 400);
        yield return WaitLayout();

        VisualElement hTracker = sv.horizontalScroller.Q(className: "unity-base-slider__tracker");
        VisualElement hDrag = sv.horizontalScroller.Q(className: "unity-base-slider__drag-container");
        Assert.IsNotNull(hTracker);
        Assert.IsFalse(ClipsOverflow(hDrag), "horizontal drag-container is not touched");
        Assert.AreNotEqual(NativeTexturePx, hTracker.resolvedStyle.width, "horizontal tracker keeps its length");
        Assert.AreEqual(hDrag.resolvedStyle.width, hTracker.resolvedStyle.width, 0.51f, "horizontal tracker spans its drag-container");
    }
}

