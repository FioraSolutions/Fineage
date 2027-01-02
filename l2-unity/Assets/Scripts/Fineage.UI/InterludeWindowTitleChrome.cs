using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude titled-window chrome: FrameBack title strip + close/minimize, overlaid on the
/// xdat window. FrameBack UTX is 16×32 with 20px opaque — draw Normal (1:1 crop), never
/// StretchToFill (that squishes the bevel and clips the title). MapBack windows get a
/// semi-transparent FrameBack-blue fill under the Find row (behind controls) so the black
/// MapBack gutter is not a solid strip — retail reads as translucent chrome like chat.
/// </summary>
public static class InterludeWindowTitleChrome
{
    public const float TitleBarHeight = 20f;
    /// <summary>MinimapCtrl.y in MinimapWnd — chrome fill covers MapBack above the map hole.</summary>
    public const float MapBackChromeBottom = 51f;
    /// <summary>Just above the bottom button row — MapBack art ends ~392 with transparent pad to 413.</summary>
    public const float MapBackFooterTop = 379f;
    public const string TitleBarName = "InterludeTitleBar";
    public const string ChromeFillName = "InterludeTitleChromeFill";
    public const string FooterFillName = "InterludeMapBackFooterFill";
    /// <summary>Name of the wrapper that holds the xdat tree under the title strip.</summary>
    public const string BodyName = "InterludeWindowBody";
    public const string TitleLabelName = "windows-name-label";
    public const string CloseButtonName = "Close-Window-Button";
    public const string MinimizeButtonName = "Minimize-Window-Button";
    public const string TitleBarNativeClass = "il-native-interlude-title-bar";
    public const string HeaderButtonsNativeClass = "il-native-interlude-title-buttons";
    public const string CloseButtonNativeClass = "il-native-interlude-close-btn";
    public const string MinimizeButtonNativeClass = "il-native-interlude-minimize-btn";

    const string FrameLeftPath = "Data/UI/Frame/Interlude/FrameBackLeft";
    const string FrameMidPath = "Data/UI/Frame/Interlude/FrameBackMid";
    const string FrameRightPath = "Data/UI/Frame/Interlude/FrameBackRight";
    const string ClosePath = "Data/UI/Frame/Interlude/FrameCloseBtn";
    const string CloseOverPath = "Data/UI/Frame/Interlude/frameclosebtn_over";
    const string CloseDownPath = "Data/UI/Frame/Interlude/FrameCloseOnBtn";
    const string MiniPath = "Data/UI/Frame/Interlude/FrameMiniBtn";
    const string MiniOverPath = "Data/UI/Frame/Interlude/frameminibtn_over";
    const string MiniDownPath = "Data/UI/Frame/Interlude/FrameMiniOnBtn";
    const string FontPath = "Data/UI/Font/tahoma";

    /// <summary>Gold outer edge used by Inventory Interlude template (FrameBack accent).</summary>
    static readonly Color OuterBorder = new Color32(140, 120, 70, 255);

    /// <summary>
    /// FrameBackMid body blue with MapBack-like alpha (~200) — translucent over the world,
    /// same family as chat frame wash.
    /// </summary>
    static readonly Color FrameBackFill = new Color32(16, 25, 51, 200);

    /// <summary>Opaque MapBack footer chrome — plugs the transparent pad under Current Loc / Enlarge.</summary>
    static readonly Color MapBackFooterFill = new Color32(35, 34, 35, 255);

    static readonly ConditionalWeakTable<VisualElement, string> PendingRuntimeTitles = new();

    sealed class TitleBarState
    {
        public string LastLayoutTitle = "";
    }

    /// <summary>
    /// Sets the live window title without losing it on the next <see cref="EnsureTitleBar"/> layout pass.
    /// Safe to call before the title bar exists (pending until the bar is created).
    /// </summary>
    public static void SetRuntimeWindowTitle(VisualElement windowHost, string title)
    {
        if (windowHost == null)
            return;

        string value = title ?? "";
        VisualElement bar = windowHost.Q(TitleBarName);
        if (bar != null)
        {
            Label label = bar.Q<Label>(TitleLabelName);
            if (label != null)
                label.text = value;
            return;
        }

        PendingRuntimeTitles.AddOrUpdate(windowHost, value);
    }

    public static bool NeedsChrome(InterludeLayoutControl root)
    {
        if (root == null)
            return false;
        bool hasTitle = !string.IsNullOrEmpty(root.text) || root.name == "ItemEnchantWnd";
        if (!hasTitle)
            return false;
        return root.width >= 100f && root.height >= 100f;
    }

    /// <summary>
    /// ItemEnchantWnd's itemenchant_back (256x512, 380px active art) starts below the 20px title bar
    /// so the 6x9 slot grid aligns with ItemWnd at (9, 48) and the footer aligns with btnOK/btnCancel at y=372.
    /// </summary>
    public static float BackTexOffsetY(InterludeLayoutControl root)
    {
        if (root != null && root.name == "ItemEnchantWnd")
            return TitleBarHeight;
        return 0f;
    }

    public static VisualElement Ensure(
        VisualElement windowHost,
        InterludeLayoutControl root,
        float contentWidth,
        float contentHeight)
    {
        if (windowHost == null || root == null)
            return windowHost;

        VisualElement body = windowHost.Q(BodyName);
        if (body == null)
        {
            body = new VisualElement { name = BodyName };
            windowHost.Add(body);
            for (int i = windowHost.childCount - 1; i >= 0; i--)
            {
                VisualElement child = windowHost[i];
                if (child == body || child.name == TitleBarName || child.name == ChromeFillName)
                    continue;
                if (!child.ClassListContains("il-xdat"))
                    continue;
                body.Insert(0, child);
            }
        }

        body.style.position = Position.Absolute;
        body.style.left = 0f;
        body.style.top = 0f;
        body.style.width = contentWidth;
        body.style.height = contentHeight;
        body.style.marginLeft = 0f;
        body.style.marginRight = 0f;
        body.style.marginTop = 0f;
        body.style.marginBottom = 0f;
        body.style.paddingLeft = 0f;
        body.style.paddingRight = 0f;
        body.style.paddingTop = 0f;
        body.style.paddingBottom = 0f;
        body.style.overflow = Overflow.Visible;

        // Previous revision put fill on the host above the body and hid Find / World Info.
        for (int i = windowHost.childCount - 1; i >= 0; i--)
        {
            VisualElement child = windowHost[i];
            if (child.name == ChromeFillName || child.name == FooterFillName)
                child.RemoveFromHierarchy();
        }

        EnsureTitleBar(windowHost, root.text ?? "");
        EnsureMapBackChromeFill(body, root, contentWidth);
        EnsureMapBackFooterFill(body, root, contentWidth, contentHeight);
        ApplyOuterBorder(windowHost);

        // Title stays above body; fill lives inside body under Find/World Info.
        VisualElement bar = windowHost.Q(TitleBarName);
        if (bar != null)
            bar.BringToFront();
        return body;
    }

    public static void ApplyOuterBorder(VisualElement host)
    {
        if (host == null)
            return;
        host.style.borderTopWidth = 1f;
        host.style.borderBottomWidth = 1f;
        host.style.borderLeftWidth = 1f;
        host.style.borderRightWidth = 1f;
        host.style.borderTopColor = OuterBorder;
        host.style.borderBottomColor = OuterBorder;
        host.style.borderLeftColor = OuterBorder;
        host.style.borderRightColor = OuterBorder;
    }

    /// <summary>
    /// Draws the 1px outer border as an absolute overlay so the host content box
    /// stays the full window size. A border on the host itself shrinks the inner
    /// box and shifts SystemMenuWnd icons off the xdat (13, 29) origin.
    /// </summary>
    public static void ApplyOuterBorderOverlay(VisualElement host)
    {
        if (host == null)
            return;

        const string overlayName = "InterludeOuterBorderOverlay";
        VisualElement overlay = host.Q(overlayName);
        if (overlay == null)
        {
            overlay = new VisualElement { name = overlayName };
            overlay.pickingMode = PickingMode.Ignore;
            host.Add(overlay);
        }

        overlay.style.position = Position.Absolute;
        overlay.style.left = 0;
        overlay.style.top = 0;
        overlay.style.right = 0;
        overlay.style.bottom = 0;
        overlay.style.borderTopWidth = 1f;
        overlay.style.borderBottomWidth = 1f;
        overlay.style.borderLeftWidth = 1f;
        overlay.style.borderRightWidth = 1f;
        overlay.style.borderTopColor = OuterBorder;
        overlay.style.borderBottomColor = OuterBorder;
        overlay.style.borderLeftColor = OuterBorder;
        overlay.style.borderRightColor = OuterBorder;
        overlay.BringToFront();
    }

    static bool IsMapBackWindow(InterludeLayoutControl root)
    {
        string tex = root.texture ?? "";
        return tex.IndexOf("MapBack") >= 0;
    }

    /// <summary>
    /// Semi-transparent FrameBack wash on the MapBack black gutter (y=20..51), as the first
    /// body child so Find / World Info / combo paint above it (they dissolved when fill was
    /// brought in front of the body).
    /// </summary>
    static void EnsureMapBackChromeFill(VisualElement body, InterludeLayoutControl root, float contentWidth)
    {
        VisualElement fill = body.Q(ChromeFillName);
        if (!IsMapBackWindow(root))
        {
            if (fill != null)
                fill.style.display = DisplayStyle.None;
            return;
        }

        if (fill == null)
        {
            fill = new VisualElement { name = ChromeFillName };
            fill.pickingMode = PickingMode.Ignore;
            body.Insert(0, fill);
        }
        else if (body.IndexOf(fill) > 0)
            body.Insert(0, fill);

        fill.style.display = DisplayStyle.Flex;
        fill.style.position = Position.Absolute;
        fill.style.left = 0f;
        fill.style.top = TitleBarHeight;
        fill.style.width = contentWidth;
        fill.style.height = MapBackChromeBottom - TitleBarHeight;
        fill.style.backgroundColor = FrameBackFill;
        fill.style.backgroundImage = StyleKeyword.None;
        fill.pickingMode = PickingMode.Ignore;
    }

    /// <summary>
    /// MapBack UTX is opaque only to ~y=392; window is 413. Paint opaque footer under the
    /// button row so the world does not show through Current Loc / Enlarge.
    /// </summary>
    static void EnsureMapBackFooterFill(
        VisualElement body, InterludeLayoutControl root, float contentWidth, float contentHeight)
    {
        VisualElement fill = body.Q(FooterFillName);
        if (!IsMapBackWindow(root) || contentHeight <= MapBackFooterTop)
        {
            if (fill != null)
                fill.style.display = DisplayStyle.None;
            return;
        }

        if (fill == null)
        {
            fill = new VisualElement { name = FooterFillName };
            fill.pickingMode = PickingMode.Ignore;
            body.Insert(0, fill);
        }
        else if (body.IndexOf(fill) > 0)
            body.Insert(0, fill);

        fill.style.display = DisplayStyle.Flex;
        fill.style.position = Position.Absolute;
        fill.style.left = 0f;
        fill.style.top = MapBackFooterTop;
        fill.style.width = contentWidth;
        fill.style.height = contentHeight - MapBackFooterTop;
        fill.style.backgroundColor = MapBackFooterFill;
        fill.style.backgroundImage = StyleKeyword.None;
        fill.pickingMode = PickingMode.Ignore;
    }

    /// <summary>
    /// Ensures a standard Interlude 20px titlebar (FrameBackLeft with gold triangle, FrameBackMid,
    /// FrameBackRight, Minimize-Window-Button and Close-Window-Button with hover/active states)
    /// exists on <paramref name="windowHost"/>. Set <paramref name="absolutePositioned"/> to false
    /// for native flex-column windows so the bar flows naturally at index 0.
    /// </summary>
    public static VisualElement EnsureTitleBar(
        VisualElement windowHost,
        string title,
        bool absolutePositioned = true)
    {
        if (windowHost == null)
            return null;

        string layoutTitle = title ?? "";
        VisualElement bar = windowHost.Q(TitleBarName);
        bool created = false;
        if (bar == null)
        {
            bar = BuildTitleBar();
            created = true;
            if (absolutePositioned)
                windowHost.Add(bar);
            else
                windowHost.Insert(0, bar);
        }

        if (absolutePositioned)
        {
            bar.style.position = Position.Absolute;
            bar.style.left = 0f;
            bar.style.top = 0f;
            bar.style.right = 0f;
        }
        else
        {
            bar.style.position = Position.Relative;
            bar.style.left = StyleKeyword.Null;
            bar.style.top = StyleKeyword.Null;
            bar.style.right = StyleKeyword.Null;
            bar.style.flexShrink = 0f;
            bar.style.flexGrow = 0f;
        }

        bar.style.height = TitleBarHeight;
        bar.style.width = Length.Percent(100f);
        bar.style.overflow = Overflow.Hidden;

        var state = bar.userData as TitleBarState;
        if (state == null)
        {
            state = new TitleBarState();
            bar.userData = state;
        }

        Label label = bar.Q<Label>(TitleLabelName);
        if (label != null && (created || layoutTitle != state.LastLayoutTitle))
        {
            state.LastLayoutTitle = layoutTitle;
            if (created && PendingRuntimeTitles.TryGetValue(windowHost, out string pending))
            {
                label.text = pending;
                PendingRuntimeTitles.Remove(windowHost);
            }
            else
                label.text = layoutTitle;
        }
        else if (created && label != null)
            state.LastLayoutTitle = layoutTitle;

        PaintFramePiece(bar.Q("Left-Frame-Element"), FrameLeftPath, stretchWidth: false);
        PaintFramePiece(bar.Q("Center-Frame-Element"), FrameMidPath, stretchWidth: true);
        PaintFramePiece(bar.Q("Right-Frame-Element"), FrameRightPath, stretchWidth: false);
        PaintButtonWithStates(bar.Q(MinimizeButtonName), MiniPath, MiniOverPath, MiniDownPath);
        PaintButtonWithStates(bar.Q(CloseButtonName), ClosePath, CloseOverPath, CloseDownPath);
        return bar;
    }

    static VisualElement BuildTitleBar()
    {
        var bar = new VisualElement { name = TitleBarName };
        bar.AddToClassList(TitleBarNativeClass);
        bar.AddToClassList("drag-area");
        bar.style.flexDirection = FlexDirection.Row;
        bar.style.alignItems = Align.Stretch;
        bar.style.overflow = Overflow.Hidden;
        bar.pickingMode = PickingMode.Position;

        var left = new VisualElement { name = "Left-Frame-Element" };
        left.style.flexGrow = 0f;
        left.style.width = 16f;
        left.style.minWidth = 16f;
        left.style.maxWidth = 16f;
        left.style.height = TitleBarHeight;
        left.style.overflow = Overflow.Hidden;
        left.pickingMode = PickingMode.Ignore;

        var mid = new VisualElement { name = "Center-Frame-Element" };
        mid.style.flexGrow = 1f;
        mid.style.flexShrink = 1f;
        mid.style.height = TitleBarHeight;
        mid.style.overflow = Overflow.Hidden;
        mid.style.flexDirection = FlexDirection.Row;
        mid.style.alignItems = Align.Center;
        mid.style.paddingLeft = 6f;
        mid.pickingMode = PickingMode.Ignore;

        var label = new Label { name = TitleLabelName };
        label.style.marginLeft = 0f;
        label.style.marginRight = 0f;
        label.style.marginTop = 0f;
        label.style.marginBottom = 0f;
        label.style.paddingLeft = 0f;
        label.style.paddingRight = 0f;
        label.style.paddingTop = 0f;
        label.style.paddingBottom = 0f;
        label.style.color = new Color(240f / 255f, 240f / 255f, 240f / 255f);
        label.style.fontSize = 12f;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        label.style.flexGrow = 1f;
        label.style.overflow = Overflow.Hidden;
        Font font = Resources.Load<Font>(FontPath);
        if (font != null)
            label.style.unityFont = font;
        label.pickingMode = PickingMode.Ignore;
        mid.Add(label);

        var right = new VisualElement { name = "Right-Frame-Element" };
        right.style.flexGrow = 0f;
        right.style.width = 16f;
        right.style.minWidth = 16f;
        right.style.maxWidth = 16f;
        right.style.height = TitleBarHeight;
        right.style.overflow = Overflow.Hidden;
        right.pickingMode = PickingMode.Ignore;

        var buttons = new VisualElement { name = "HeaderButtons" };
        buttons.AddToClassList(HeaderButtonsNativeClass);
        buttons.style.position = Position.Absolute;
        buttons.style.right = 2f;
        buttons.style.top = 2f;
        buttons.style.flexDirection = FlexDirection.Row;
        buttons.style.height = 16f;
        buttons.style.width = 36f;
        buttons.style.alignItems = Align.Center;
        buttons.pickingMode = PickingMode.Position;

        buttons.Add(MakeSysButton(MinimizeButtonName, "minimize-btn btn-coll-frame"));
        buttons.Add(MakeSysButton(CloseButtonName, "close-btn btn-close-frame"));

        bar.Add(left);
        bar.Add(mid);
        bar.Add(right);
        bar.Add(buttons);
        return bar;
    }

    static Button MakeSysButton(string name, string classNames)
    {
        var button = new Button { name = name };
        foreach (string part in classNames.Split(' '))
        {
            if (!string.IsNullOrEmpty(part))
                button.AddToClassList(part);
        }

        button.style.width = 16f;
        button.style.height = 16f;
        button.style.minWidth = 16f;
        button.style.minHeight = 16f;
        button.style.marginLeft = 0f;
        button.style.marginRight = name == CloseButtonName ? 0f : 2f;
        button.style.marginTop = 0f;
        button.style.marginBottom = 0f;
        button.style.paddingLeft = 0f;
        button.style.paddingRight = 0f;
        button.style.paddingTop = 0f;
        button.style.paddingBottom = 0f;
        button.style.borderTopWidth = 0f;
        button.style.borderBottomWidth = 0f;
        button.style.borderLeftWidth = 0f;
        button.style.borderRightWidth = 0f;
        button.style.backgroundColor = Color.clear;
        button.text = "";
        button.pickingMode = PickingMode.Position;
        if (name == CloseButtonName)
            button.AddToClassList(CloseButtonNativeClass);
        else if (name == MinimizeButtonName)
            button.AddToClassList(MinimizeButtonNativeClass);
        return button;
    }

    /// <summary>
    /// FrameBack is 16×32 with 20px opaque. Paint at texture pixel size from the top-left
    /// and crop with overflow — StretchToFill was squashing 32→20 so the bevel + title clipped.
    /// Mid stretches only on X (full bar width) while keeping native height for the crop.
    /// </summary>
    static void PaintFramePiece(VisualElement ele, string resourcesPath, bool stretchWidth)
    {
        if (ele == null)
            return;
        Texture2D texture = Resources.Load<Texture2D>(resourcesPath);
        if (texture == null)
        {
            Debug.LogError(
                "[InterludeTitleChrome] missing FrameBack texture Resources key '" +
                resourcesPath + "'.");
            return;
        }

        ele.style.backgroundImage = new StyleBackground(texture);
        ele.style.backgroundColor = Color.clear;
        ele.style.overflow = Overflow.Hidden;
        ele.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
        Length sizeX = stretchWidth
            ? Length.Percent(100f)
            : new Length(texture.width);
        ele.style.backgroundSize = new BackgroundSize(sizeX, new Length(texture.height));
        ele.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, 0f);
        ele.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, 0f);
        ele.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
    }

    static void PaintButtonWithStates(
        VisualElement ele,
        string normalPath,
        string overPath,
        string downPath)
    {
        if (ele == null)
            return;
        Texture2D normal = Resources.Load<Texture2D>(normalPath);
        if (normal == null)
        {
            Debug.LogError(
                "[InterludeTitleChrome] missing FrameBack texture Resources key '" +
                normalPath + "'.");
            return;
        }

        Texture2D over = Resources.Load<Texture2D>(overPath);
        if (over == null)
        {
            Debug.LogError(
                "[InterludeTitleChrome] missing over texture Resources key '" +
                overPath + "'.");
            over = normal;
        }

        Texture2D down = Resources.Load<Texture2D>(downPath);
        if (down == null)
        {
            Debug.LogError(
                "[InterludeTitleChrome] missing down texture Resources key '" +
                downPath + "'.");
            down = over;
        }

        ele.style.backgroundImage = new StyleBackground(normal);
        ele.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        ele.style.backgroundColor = Color.clear;

        if (ele.userData is string tag && tag == "InterludeTitleChromeStatesWired")
            return;
        ele.userData = "InterludeTitleChromeStatesWired";

        bool hovered = false;
        ele.RegisterCallback<MouseEnterEvent>(_ =>
        {
            hovered = true;
            ele.style.backgroundImage = new StyleBackground(over);
        });
        ele.RegisterCallback<MouseLeaveEvent>(_ =>
        {
            hovered = false;
            ele.style.backgroundImage = new StyleBackground(normal);
        });
        ele.RegisterCallback<MouseDownEvent>(_ =>
        {
            ele.style.backgroundImage = new StyleBackground(down);
        }, TrickleDown.TrickleDown);
        ele.RegisterCallback<MouseUpEvent>(_ =>
        {
            ele.style.backgroundImage = new StyleBackground(hovered ? over : normal);
        }, TrickleDown.TrickleDown);
    }
}
