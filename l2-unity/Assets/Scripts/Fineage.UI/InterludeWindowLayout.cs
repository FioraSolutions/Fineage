using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Builds a window from the layout asset generated from docs/ui-original.
/// Missing window, texture, or resolved size is logged with the window and control name.
/// </summary>
public static class InterludeWindowLayout
{
    public const string ResourcesKey = "Data/UI/Interlude/WindowLayouts";
    const string PlacedClass = "il-layout-placed";
    const string TextureBoundClass = "il-tex-bound";
    /// <summary>SmallWnd plate groups (BackTex / BackExpTex) that must stay behind the window content.</summary>
    const string BackdropClass = "il-xdat-backdrop";
    const string DefaultFontResource = "Data/UI/Font/tahoma";

    /// <summary>
    /// Every xdat control that draws a value as a filled track. They all become a background element with a
    /// <c>&lt;name&gt;__fill</c> child, and their own texture is the fill rather than a stamped picture:
    /// <c>StatusBar</c> (StatusWnd CP/HP/MP/EXP), <c>BarCtrl</c> (party rows, target, pet HP/MP) and
    /// <c>Progress</c> (SummonedStatusWnd.progFATIGUE — the servitor lifetime bar, which stores its fill in
    /// barTexture instead of foreTexture). Kept in one place because every gauge has to pass the same three
    /// checks: create the fill, skip the Normal-crop stamp, size the fill from the track.
    /// </summary>
    static bool IsGaugeControl(string type) =>
        type == "StatusBar" || type == "BarCtrl" || type == "Progress";

    /// <summary>
    /// Interlude TextBox xdat uses <c>autosize</c> 1 or -1 for size-to-content; both must share the same
    /// runtime rules in <see cref="ApplyRect"/> and <see cref="ApplyTextStyle"/>.
    /// </summary>
    internal static bool IsAutosizeControl(InterludeLayoutControl control) =>
        control != null && (control.autosize == 1 || control.autosize == -1);

    static bool _loadAttempted;
    static InterludeLayoutFile _file;
    static Dictionary<string, InterludeLayoutWindow> _byName;
    static bool _inLayout;
    static readonly HashSet<string> _logged = new HashSet<string>();

    public static bool Apply(VisualElement host, string windowName)
    {
        if (host == null)
        {
            Debug.LogError("[InterludeLayout] Apply was given a null host for window '" + windowName + "'.");
            return false;
        }

        InterludeLayoutWindow window = Find(windowName);
        if (window == null)
            return false;

        // xdat windows anchored to another window (TutorialBtnWnd / QuestBtnWnd / MailBtnWnd above ChatWnd,
        // SystemMsgWnd above ChatWnd) carry no screen placement: their host is positioned by its owner,
        // exactly like the summon plates that share one slot. PlaceOnParent would log a placement error.
        if (window.placementKnown == 0)
            return ApplyAtOrigin(host, windowName);

        bool placed = host.ClassListContains(PlacedClass);
        float rootWidth;
        float rootHeight;
        bool haveSize = TryLiveRootSize(host, window, placed, out rootWidth, out rootHeight);
        if (!placed)
            PlaceHost(host, window, rootWidth, rootHeight);

        if (!haveSize)
            return true;

        LayoutChildren(host, window, rootWidth, rootHeight);
        return true;
    }

    public static bool TryWindowSize(string windowName, out float width, out float height)
    {
        width = 0f;
        height = 0f;
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null || window.controls.Length == 0)
            return false;
        width = window.controls[0].width;
        height = window.controls[0].height;
        return width > 0f && height > 0f;
    }

    /// <summary>
    /// Screen placement of a window from its <c>wndDefPos</c> record. Needed when several xdat Windows share one
    /// HUD slot (PetStatusWnd and SummonedStatusWnd are both TOP_LEFT 0,84) and the caller has to keep them on
    /// the same spot while each still lays out its own plate.
    /// </summary>
    public static bool TryWindowPlacement(
        string windowName, out string alignment, out float x, out float y)
    {
        alignment = "";
        x = 0f;
        y = 0f;
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.placementKnown == 0)
            return false;
        alignment = window.alignment ?? "";
        x = window.placeX;
        y = window.placeY;
        return true;
    }

    /// <summary>
    /// Moves and sizes <paramref name="host"/> to the window's screen placement from the extracted layout without
    /// laying out its controls. Needed when several xdat Windows share one HUD slot (PetStatusWnd and
    /// SummonedStatusWnd are both TOP_LEFT 0,84): one host carries the slot, and each plate is then laid out
    /// inside it. Uses the same rules as <see cref="Apply"/> so every alignment keeps working.
    /// </summary>
    public static bool PlaceOnly(VisualElement host, string windowName)
    {
        if (host == null)
        {
            Debug.LogError("[InterludeLayout] PlaceOnly was given a null host for window '" + windowName + "'.");
            return false;
        }

        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null || window.controls.Length == 0)
            return false;

        if (!TryWindowSize(windowName, out float rootWidth, out float rootHeight))
        {
            Debug.LogError(
                "[InterludeLayout] window '" + windowName + "' has no positive root size — PlaceOnly cannot place it.");
            return false;
        }

        host.RemoveFromClassList(PlacedClass);
        // Mark it placed so the host is not treated as an unpositioned UXML element by later Apply calls, but do
        // not register the layout callback: only the plates inside this host lay out their own controls, and a
        // callback here would run LayoutChildren over the same window a second time.
        host.AddToClassList(PlacedClass);
        host.style.position = Position.Absolute;
        host.style.marginLeft = 0f;
        host.style.marginRight = 0f;
        host.style.marginTop = 0f;
        host.style.marginBottom = 0f;
        host.style.paddingLeft = 0f;
        host.style.paddingRight = 0f;
        host.style.paddingTop = 0f;
        host.style.paddingBottom = 0f;
        host.style.overflow = Overflow.Visible;
        host.style.width = rootWidth;
        host.style.height = rootHeight;
        if (window.placementKnown == 0)
        {
            Debug.LogError(
                "[InterludeLayout] window '" + windowName + "' has no screen placement in the extracted layout; " +
                "PlaceOnly cannot put it on the HUD.");
            return false;
        }

        PlaceOnParent(host, window);
        return true;
    }

    /// <summary>
    /// Lays out a window's controls inside <paramref name="host"/> at the host's own origin instead of moving the
    /// host to the window's screen placement. Used when two xdat windows are drawn as one stack (the pet and
    /// servitor summon plates) and only the outer container is placed.
    /// </summary>
    public static bool ApplyAtOrigin(VisualElement host, string windowName)
    {
        if (host == null)
        {
            Debug.LogError("[InterludeLayout] ApplyAtOrigin was given a null host for window '" + windowName + "'.");
            return false;
        }

        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null || window.controls.Length == 0)
            return false;

        host.AddToClassList(PlacedClass);
        host.style.position = Position.Absolute;
        host.style.left = 0f;
        host.style.top = 0f;
        host.style.marginLeft = 0f;
        host.style.marginRight = 0f;
        host.style.marginTop = 0f;
        host.style.marginBottom = 0f;
        host.style.paddingLeft = 0f;
        host.style.paddingRight = 0f;
        host.style.paddingTop = 0f;
        host.style.paddingBottom = 0f;
        host.style.overflow = Overflow.Visible;

        float rootWidth = window.controls[0].width;
        float rootHeight = window.controls[0].height;
        if (rootWidth <= 0f || rootHeight <= 0f)
        {
            Debug.LogError(
                "[InterludeLayout] window '" + windowName + "' has no positive root size (" +
                rootWidth + "x" + rootHeight + ") — ApplyAtOrigin cannot lay it out.");
            return false;
        }

        host.style.width = rootWidth;
        host.style.height = rootHeight;
        LayoutChildren(host, window, rootWidth, rootHeight);

        string captured = window.name;
        host.RegisterCallback<GeometryChangedEvent>(_ => OnHostGeometry(host, captured));
        return true;
    }

    public static bool TryMeasure(string windowName, string controlName, out float width, out float height)
    {
        width = 0f;
        height = 0f;
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null || window.controls.Length == 0)
            return false;

        float rootWidth = window.controls[0].width;
        float rootHeight = window.controls[0].height;
        if (rootWidth <= 0f || rootHeight <= 0f)
            return false;

        string error;
        if (!InterludeLayoutGeometry.TryResolve(window, rootWidth, rootHeight, out InterludeLayoutGeometry.Result resolved, out error))
        {
            LogOnce(windowName + "/" + controlName, "[InterludeLayout] " + windowName + ": " + error);
            return false;
        }

        InterludeLayoutGeometry.Size size;
        if (!resolved.TryGet(controlName, out size) || !size.HasWidth || !size.HasHeight)
            return false;
        width = size.Width;
        height = size.Height;
        return width > 0f && height > 0f;
    }

    /// <summary>
    /// Resolved rect of one control from the extracted layout, in window space. Used where a UXML
    /// widget has to line up with an authored control it has no layout relationship with (the frame
    /// expander sits in the rail, the close button in the plate, but retail draws them on one line).
    /// </summary>
    public static bool TryControlRect(
        string windowName,
        string controlName,
        out float left,
        out float top,
        out float width,
        out float height)
    {
        left = 0f;
        top = 0f;
        width = 0f;
        height = 0f;
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null || window.controls.Length == 0)
            return false;

        float rootWidth = window.controls[0].width;
        float rootHeight = window.controls[0].height;
        if (rootWidth <= 0f || rootHeight <= 0f)
            return false;

        string error;
        if (!InterludeLayoutGeometry.TryResolve(window, rootWidth, rootHeight, out InterludeLayoutGeometry.Result resolved, out error))
        {
            LogOnce(windowName + "/" + controlName, "[InterludeLayout] " + windowName + ": " + error);
            return false;
        }

        InterludeLayoutGeometry.Size size;
        if (!resolved.TryGet(controlName, out size) || !size.HasWidth || !size.HasHeight)
            return false;
        left = size.Left;
        top = size.Top;
        width = size.Width;
        height = size.Height;
        return width > 0f && height > 0f;
    }

    public static string ControlText(string windowName, string controlName)
    {
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null)
            return "";
        for (int i = 0; i < window.controls.Length; i++)
        {
            if (window.controls[i].name == controlName)
                return window.controls[i].text ?? "";
        }

        return "";
    }

    public static int ControlMaxLength(string windowName, string controlName)
    {
        InterludeLayoutControl control = FindControl(windowName, controlName);
        return control == null ? 0 : control.maxLength;
    }

    public static void SetPressed(VisualElement element, string windowName, string controlName, bool pressed)
    {
        if (element == null)
            return;
        InterludeLayoutControl control = FindControl(windowName, controlName);
        if (control == null)
            return;
        string path = pressed && !string.IsNullOrEmpty(control.texturePushed)
            ? control.texturePushed
            : control.texture;
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError(
                "[InterludeLayout] window '" + windowName + "' control '" + controlName +
                "' has no " + (pressed ? "pushed" : "normal") + " texture.");
            return;
        }

        Texture2D texture = LoadTexture(path, windowName, controlName, pressed ? "pushedTex" : "texture");
        if (texture != null)
            element.style.backgroundImage = new StyleBackground(texture);
    }

    /// <summary>
    /// TextureCtrl draw-mode check used by the renderer: true when the control paints its whole texture
    /// stretched into a different box. Those need <see cref="SetBackground"/> clipping instead, because UTX
    /// art is often a padded sheet (TradeWnd.Trade_Back 256×512 carrying a 256×451 window face,
    /// Calculate.Calculate12_back 512×128 carrying a 306×128 body) and ScaleAndCrop would cut the art edge.
    /// </summary>
    public static bool IsFullTextureStretch(string windowName, string controlName)
    {
        InterludeLayoutControl control = FindControl(windowName, controlName);
        if (control == null || control.texType != "Stretch")
            return false;
        if (control.uvU != 0f || control.uvV != 0f)
            return false;
        return control.uvW <= 0f && control.uvH <= 0f;
    }

#if UNITY_EDITOR
    public static void ResetForEditModeTests()
    {
        _loadAttempted = false;
        _file = null;
        _byName = null;
        _logged.Clear();
        InterludeNameCtrlLayout.ResetForEditModeTests();
    }
#endif

    static void PlaceHost(VisualElement host, InterludeLayoutWindow window, float rootWidth, float rootHeight)
    {
        host.AddToClassList(PlacedClass);
        host.style.position = Position.Absolute;
        host.style.marginLeft = 0f;
        host.style.marginRight = 0f;
        host.style.marginTop = 0f;
        host.style.marginBottom = 0f;
        host.style.paddingLeft = 0f;
        host.style.paddingRight = 0f;
        host.style.paddingTop = 0f;
        host.style.paddingBottom = 0f;
        host.style.overflow = Overflow.Visible;
        if (window.stretchToParent != 0)
        {
            host.style.left = 0f;
            host.style.top = 0f;
            host.style.right = 0f;
            host.style.bottom = 0f;
            host.style.width = Length.Percent(100f);
            host.style.height = Length.Percent(100f);
        }
        else
        {
            host.style.width = rootWidth;
            host.style.height = rootHeight;
            if (window.placementKnown == 0)
            {
                LogOnceWarning(
                    "place:" + window.name,
                    "[InterludeLayout] window '" + window.name +
                    "' has no screen placement in the extracted layout. " +
                    "Internal controls were placed; the window was not moved.");
            }
            else
            {
                PlaceOnParent(host, window);
            }
        }

        string captured = window.name;
        host.RegisterCallback<GeometryChangedEvent>(_ => OnHostGeometry(host, captured));
    }

    static void OnHostGeometry(VisualElement host, string windowName)
    {
        if (_inLayout || host == null || !host.ClassListContains(PlacedClass))
            return;
        InterludeLayoutWindow window = Find(windowName);
        if (window == null)
            return;
        float rootWidth;
        float rootHeight;
        if (!TryLiveRootSize(host, window, true, out rootWidth, out rootHeight))
            return;
        LayoutChildren(host, window, rootWidth, rootHeight);
    }

    static bool TryLiveRootSize(
        VisualElement host,
        InterludeLayoutWindow window,
        bool placed,
        out float rootWidth,
        out float rootHeight)
    {
        rootWidth = 0f;
        rootHeight = 0f;
        if (window.controls == null || window.controls.Length == 0)
        {
            Debug.LogError("[InterludeLayout] window '" + window.name + "' has no controls.");
            return false;
        }

        if (window.stretchToParent != 0)
        {
            float w = host.resolvedStyle.width;
            float h = host.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 1f || h <= 1f)
                return false;
            rootWidth = w;
            rootHeight = h;
            return true;
        }

        rootWidth = window.controls[0].width;
        rootHeight = window.controls[0].height;
        if (rootWidth <= 0f || rootHeight <= 0f)
        {
            Debug.LogError(
                "[InterludeLayout] window '" + window.name +
                "' resolved no positive size (" + rootWidth + "x" + rootHeight + ").");
            return false;
        }

        if (placed)
        {
            float w = host.resolvedStyle.width;
            float h = host.resolvedStyle.height;
            if (!float.IsNaN(w) && w > 1f)
                rootWidth = w;
            if (!float.IsNaN(h) && h > 1f)
                rootHeight = h;
        }

        return true;
    }

    static void PlaceOnParent(VisualElement host, InterludeLayoutWindow window)
    {
        float width = window.controls[0].width;
        float height = window.controls[0].height;
        host.style.left = StyleKeyword.Auto;
        host.style.right = StyleKeyword.Auto;
        host.style.top = StyleKeyword.Auto;
        host.style.bottom = StyleKeyword.Auto;
        host.style.translate = new Translate(0f, 0f);
        string alignment = window.alignment ?? "";
        float x = window.placeX;
        float y = window.placeY;
        if (alignment == "TOP_LEFT")
        {
            host.style.left = x;
            host.style.top = y;
            return;
        }

        if (alignment == "TOP_CENTER")
        {
            host.style.left = Length.Percent(50f);
            host.style.top = y;
            host.style.translate = new Translate(Pixel(-width * 0.5f + x), Pixel(0f));
            return;
        }

        if (alignment == "TOP_RIGHT")
        {
            host.style.right = -x;
            host.style.top = y;
            return;
        }

        if (alignment == "BOTTOM_LEFT")
        {
            host.style.left = x;
            host.style.bottom = -y;
            return;
        }

        if (alignment == "BOTTOM_CENTER")
        {
            host.style.left = Length.Percent(50f);
            host.style.bottom = -y;
            host.style.translate = new Translate(Pixel(-width * 0.5f + x), Pixel(0f));
            return;
        }

        if (alignment == "BOTTOM_RIGHT")
        {
            host.style.right = -x;
            host.style.bottom = -y;
            return;
        }

        if (alignment == "CENTER_LEFT")
        {
            host.style.left = x;
            host.style.top = Length.Percent(50f);
            host.style.translate = new Translate(Pixel(0f), Pixel(-height * 0.5f + y));
            return;
        }

        if (alignment == "CENTER_RIGHT")
        {
            host.style.right = -x;
            host.style.top = Length.Percent(50f);
            host.style.translate = new Translate(Pixel(0f), Pixel(-height * 0.5f + y));
            return;
        }

        if (alignment == "CENTER")
        {
            host.style.left = Length.Percent(50f);
            host.style.top = Length.Percent(50f);
            host.style.translate = new Translate(Pixel(-width * 0.5f + x), Pixel(-height * 0.5f + y));
            return;
        }

        Debug.LogError(
            "[InterludeLayout] window '" + window.name +
            "' alignment '" + alignment + "' is not an extracted alignment.");
    }

    static Length Pixel(float value)
    {
        return new Length(value, LengthUnit.Pixel);
    }

    static void LayoutChildren(VisualElement host, InterludeLayoutWindow window, float rootWidth, float rootHeight)
    {
        string error;
        _inLayout = true;
        try
        {
            if (!InterludeLayoutGeometry.TryResolve(
                    window, rootWidth, rootHeight, out InterludeLayoutGeometry.Result resolved, out error))
            {
                Debug.LogError("[InterludeLayout] window '" + window.name + "': " + error);
                return;
            }

            VisualElement contentHost = host;
            if (window.controls.Length > 0 && InterludeWindowTitleChrome.NeedsChrome(window.controls[0]))
            {
                contentHost = InterludeWindowTitleChrome.Ensure(
                    host, window.controls[0], rootWidth, rootHeight);
                // backTex belongs on the body under FrameBack, not under the title strip.
                host.style.backgroundImage = StyleKeyword.None;
                host.style.backgroundColor = Color.clear;
            }

            if (window.controls.Length > 0)
            {
                BindTexturesOnce(window.name, window.controls[0], contentHost);
                // Window backTex is often a padded UTX (MapBack 512² into 334×413). Stretch
                // shrinks the chrome under the still-correct xdat controls; draw Normal.
                ApplyWindowBackTex(contentHost, rootWidth, rootHeight, InterludeWindowTitleChrome.BackTexOffsetY(window.controls[0]));
            }

            // One element per control position: repeated names (the eight party plates) are addressed by
            // index, so each plate's gauges stay under their own plate instead of collapsing into one.
            var elements = new VisualElement[window.controls.Length];
            elements[0] = contentHost;

            for (int i = 1; i < window.controls.Length; i++)
            {
                InterludeLayoutControl control = window.controls[i];
                InterludeLayoutGeometry.Size size;
                if (!resolved.TryGet(i, out size))
                    continue;

                VisualElement parent = contentHost;
                int parentIndex = resolved.ParentIndex[i];
                if (parentIndex > 0 && parentIndex < elements.Length && elements[parentIndex] != null)
                    parent = elements[parentIndex];

                VisualElement element = EnsureElement(parent, window, control, OccurrenceAmongSiblings(window, resolved, i));
                if (element == null)
                    continue;
                elements[i] = element;
                if (InterludePartyPlayerNameLayout.IsPartyPlayerName(window.name, control))
                    InterludePartyPlayerNameLayout.ApplyPlayerNamePlateRect(resolved, parentIndex, ref size);
                else if (InterludeSummonStatusNameLayout.IsSummonPetName(window.name, control))
                    InterludeSummonStatusNameLayout.ApplyPetNamePlateRect(resolved, parentIndex, ref size);

                ApplyRect(window.name, control, element, size);
                BindTexturesOnce(window.name, control, element);
                ApplyTextureRegion(window.name, control, element, size);
                // An ItemWindow (TradeWnd.InventoryList/MyList/OtherList, NWindow.NCItemWindow) carries its
                // own cell grid in the xdat; the client stamps the cells, the xdat authors none.
                if (InterludeItemGrid.IsItemWindow(control))
                    InterludeItemGrid.Build(element, control);
            }

            // The plate is the background layer, so it must sit under the window content however the
            // children were created or re-parented across passes.
            SendBackdropsBehindContent(contentHost);

            // A plate-host window paints its rail on the body group; a window whose content is simply
            // inset from the root paints it on the root. Never both — that would double the strip.
            if (!PaintInsetBodyRails(window, resolved, elements))
                PaintRootGutterRail(host, window);

            BringLayoutHudNameLabelsToFront(contentHost);

            UnclipShotCaptions(host, window.name);
        }
        finally
        {
            _inLayout = false;
        }
    }

    /// <summary>
    /// Interlude SmallWnd bodies (<c>TargetStatusWnd.BackTex</c>, <c>BackExpTex</c>,
    /// <c>PartyWnd.PartyStatusWndN</c>) are authored at <c>x = 12</c> inside a 176 px window: the xdat
    /// only stores the plates, and the 12 px column to their left is the window's vertical frame rail,
    /// drawn natively by <c>NCFrameWnd</c>. Give the window that frame rail so it keeps a solid left edge.
    /// <para>
    /// The rail belongs to the <b>window</b>, not to each plate. <c>PartyWnd.uc ResizeWnd</c> calls
    /// <c>SetResizeFrameSize(10, 46 × m_CurCount)</c> once and <c>AbnormalStatusWnd.uc</c> does the same
    /// with <c>SetFrameSize</c>, so the client draws a single strip down the whole window. Painting one
    /// rail per plate produced eight short gold-capped bars with gaps between them — the "only borders
    /// appeared" party window — and two overlapping rails on <c>TargetStatusWnd</c>.
    /// </para>
    /// <para>
    /// The rail is attached to the window root so its length follows the live window height
    /// (<c>ResizeWnd</c> shrinks PartyWnd to <c>46 × m_CurCount</c>), which is exactly what the native
    /// frame does.
    /// </para>
    /// </summary>
    static bool PaintInsetBodyRails(
        InterludeLayoutWindow window,
        InterludeLayoutGeometry.Result resolved,
        VisualElement[] elements)
    {
        float gutter = 0f;
        for (int i = 1; i < window.controls.Length; i++)
        {
            InterludeLayoutControl body = window.controls[i];
            if (!IsInsetBodyGroup(body, window))
                continue;
            if (resolved.ParentIndex[i] != 0)
                continue;

            InterludeLayoutGeometry.Size bodySize;
            if (!resolved.TryGet(i, out bodySize) || !bodySize.HasHeight)
                continue;

            if (body.x > gutter)
                gutter = body.x;
        }

        if (gutter <= 0f || elements[0] == null)
            return false;

        return InterludeSmallWndLeftRail.Attach(
            elements[0],
            0f,
            gutter,
            window.name,
            ownsEdge: false) != null;
    }

    /// <summary>
    /// Interlude SmallWnd roots (<c>TargetStatusWnd</c>, <c>StatusWnd</c>, <c>AbnormalStatusWnd</c>)
    /// carry an empty root <c>backTex</c> and author their content inset from the left edge by the
    /// same gutter (<c>12</c> px in all three). Nothing is authored at <c>x = 0</c>, so that column is
    /// the window's vertical frame rail and would otherwise be a transparent hole. Paint the frame
    /// rail into it, once, from the shared chrome so every such window gets the same gold-capped
    /// strip instead of each window growing its own approximation.
    /// </summary>
    static void PaintRootGutterRail(VisualElement host, InterludeLayoutWindow window)
    {
        float gutter;
        if (!TryResolveRootGutter(window, out gutter))
            return;

        VisualElement root = host.Q<VisualElement>(window.name);
        if (root == null)
            root = host;

        // Root height is the authority and is not extractable: StatusWnd is 84 px, the buff tray
        // grows with its rows. Attach paints from live geometry and re-paints on every resize, so a
        // taller tray moves the gold bottom cap down instead of leaving it mid-panel.
        InterludeSmallWndLeftRail.Attach(root, 0f, gutter, window.name, ownsEdge: false);
    }

    /// <summary>
    /// A window is a root-gutter SmallWnd when its root has no <c>backTex</c> (the frame art is
    /// native, not xdat), it has content, nothing is authored at <c>x = 0</c>, and the leftmost
    /// content starts at a positive x. That last number is the gutter width the rail must fill.
    /// </summary>
    /// <summary>
    /// Interlude SmallWnd HUD windows inset their plate trio at x = 12; the column to the left is the
    /// native frame rail (<see cref="InterludeSmallWndLeftRail"/>). Controls such as PetStatusWnd.btnBuff
    /// sit in that gutter at x &gt; 0 but must not shrink the rail below the plate inset.
    /// </summary>
    const float SmallWndPlateInsetPx = InterludeSmallWndLeftRail.StandardGutterWidthPx;

    static bool TryResolveRootGutter(InterludeLayoutWindow window, out float gutter)
    {
        gutter = 0f;
        if (window.controls == null || window.controls.Length < 2)
            return false;

        InterludeLayoutControl rootControl = window.controls[0];
        if (!string.IsNullOrEmpty(rootControl.texture))
            return false;

        float leftmost = float.MaxValue;
        float plateInset = 0f;
        bool anyAtZero = false;
        for (int i = 1; i < window.controls.Length; i++)
        {
            InterludeLayoutControl control = window.controls[i];
            if (control.parent != window.name)
                continue;
            if (control.x == 0f)
            {
                anyAtZero = true;
                break;
            }
            if (control.x > 0f && control.x < leftmost)
                leftmost = control.x;

            string type = control.type ?? "";
            if (type == "Texture" || type == "Window")
            {
                if (control.x >= SmallWndPlateInsetPx && (plateInset <= 0f || control.x < plateInset))
                    plateInset = control.x;
            }
        }

        if (anyAtZero || leftmost == float.MaxValue)
            return false;

        gutter = leftmost;
        if (plateInset >= SmallWndPlateInsetPx && gutter < plateInset)
            gutter = plateInset;
        return true;
    }

    /// <summary>
    /// A body group is the SmallWnd plate host: a non-root <c>Window</c>/<c>Texture</c> placed at a
    /// positive x inside the window root and holding the left/center/right plate trio. That layout is
    /// what leaves the 12 px gutter; other offset hosts (a level box backplate) do not.
    /// </summary>
    static bool IsInsetBodyGroup(InterludeLayoutControl control, InterludeLayoutWindow window)
    {
        if (control == null || control.x <= 0f)
            return false;
        if (string.IsNullOrEmpty(control.parent) || control.parent != window.name)
            return false;
        string type = control.type ?? "";
        if (type != "Window" && type != "Texture")
            return false;

        int textured = 0;
        for (int i = 0; i < window.controls.Length; i++)
        {
            InterludeLayoutControl child = window.controls[i];
            if (child.parent == control.name && !string.IsNullOrEmpty(child.texture))
                textured++;
        }

        return textured >= 3;
    }

    static VisualElement EnsureElement(
        VisualElement parent,
        InterludeLayoutWindow window,
        InterludeLayoutControl control,
        int occurrence)
    {
        // Resolve the control inside its own parent, never across the whole window: the extract is a tree
        // whose repeated row families reuse the child names (PartyWnd.PartyStatusWnd0..7 each own a
        // PlayerName, ClassIcon, barCP/barHP/barMP and the two trays). A host-wide Q(name) returned row
        // 0's control and re-parented it into row 1, then into row 2, and so on, so the whole family
        // collapsed into the last row: the party window drew seven empty plates and every row after the
        // first reported its gauges missing.
        VisualElement element = FindChild(parent, control.name, occurrence);
        if (element == null)
        {
            element = CreateElement(control);
            element.name = control.name;
            element.AddToClassList("il-xdat");
            // A SmallWnd plate group (BackTex / BackExpTex) is the window's background layer: the xdat
            // authors it as the back of the window, so its dark semi-opaque art must sit behind the
            // name, gauges and close button. Appending it like any other control painted a plate
            // created by this pass over the UXML content the window already had, dimming all of it.
            // The class is what LayoutChildren sorts on, so the order is restored on every re-apply.
            if (IsInsetBodyGroup(control, window))
                element.AddToClassList(BackdropClass);
            parent.Add(element);
            // PetWnd / SummonedWnd bar textures are authored at width 0: the uc script owns their width
            // (SetWindowSize in UpdateHPBar etc.). Start them at that authored 0 once, here at creation;
            // ApplyRect never writes their width afterwards.
            if (IsScriptSizedBarTexture(window.name, control))
                element.style.width = 0f;
            return element;
        }

        if (element.parent != parent)
            parent.Add(element);
        return element;
    }

    /// <summary>
    /// Direct-child lookup by control name. The xdat extract repeats child names inside sibling row
    /// families, so a descendant query cannot tell row 3's gauge from row 0's; only the row that owns
    /// the control is a valid scope.
    /// </summary>
    static VisualElement FindChild(VisualElement parent, string name)
    {
        return FindChild(parent, name, 0);
    }

    /// <summary>
    /// Direct-child lookup of the <paramref name="occurrence"/>-th child named <paramref name="name"/>.
    /// PetWnd / SummonedWnd author two sibling background pieces both named <c>BackTexTop</c>
    /// (back1 at y=20, back2 below it); matching only the first child collapsed them into one element
    /// that ended up at the second piece's rect, so the top background under the title bar vanished.
    /// </summary>
    static VisualElement FindChild(VisualElement parent, string name, int occurrence)
    {
        if (parent == null || string.IsNullOrEmpty(name))
            return null;

        int seen = 0;
        for (int i = 0; i < parent.childCount; i++)
        {
            VisualElement child = parent[i];
            if (child.name != name)
                continue;
            if (seen == occurrence)
                return child;
            seen++;
        }

        return null;
    }

    /// <summary>How many earlier controls share this control's parent and name (its index among same-named siblings).</summary>
    static int OccurrenceAmongSiblings(
        InterludeLayoutWindow window,
        InterludeLayoutGeometry.Result resolved,
        int index)
    {
        int parentIndex = resolved.ParentIndex[index];
        string name = window.controls[index].name;
        int occurrence = 0;
        for (int j = 1; j < index; j++)
        {
            if (resolved.ParentIndex[j] == parentIndex && window.controls[j].name == name)
                occurrence++;
        }
        return occurrence;
    }

    /// <summary>
    /// Moves every marked backdrop to the front of its parent's child list, keeping their relative
    /// order. Hierarchy order is child order in UI Toolkit, so this is what decides that the plate
    /// is drawn under the window content instead of over it.
    /// </summary>
    /// <summary>
    /// NameCtrl captions use the retail HUD face and must stay above plate chrome and the painted left
    /// frame rail (#3006); both are inserted at the back of the child list during layout.
    /// </summary>
    static void BringLayoutHudNameLabelsToFront(VisualElement contentHost)
    {
        if (contentHost == null)
            return;

        if (contentHost is Label hudName && hudName.ClassListContains(InterludeHudNameStyle.ClassName))
            hudName.BringToFront();

        for (int i = 0; i < contentHost.childCount; i++)
            BringLayoutHudNameLabelsToFront(contentHost[i]);
    }

    static void SendBackdropsBehindContent(VisualElement contentHost)
    {
        if (contentHost == null)
            return;

        List<VisualElement> backdrops = null;
        for (int i = 0; i < contentHost.childCount; i++)
        {
            VisualElement child = contentHost[i];
            if (!child.ClassListContains(BackdropClass))
                continue;
            (backdrops ??= new List<VisualElement>()).Add(child);
        }

        if (backdrops == null)
            return;

        for (int i = 0; i < backdrops.Count; i++)
        {
            VisualElement backdrop = backdrops[i];
            if (contentHost.IndexOf(backdrop) == i)
                continue;
            backdrop.RemoveFromHierarchy();
            contentHost.Insert(i, backdrop);
        }
    }

    static VisualElement CreateElement(InterludeLayoutControl control)
    {
        string type = control.type ?? "";
        if (type == "Button" || type == "TabButton")
        {
            Button button = new Button();
            ClearChrome(button);
            if (type == "TabButton")
                button.AddToClassList("tab-header");
            if (!string.IsNullOrEmpty(control.text))
                button.text = control.text;
            return button;
        }

        if (type == "EffectButton")
        {
            // NCEffectButton: one clickable face, the glow/strobe is drawn by HudNotificationButtons.
            Button effect = new Button();
            ClearChrome(effect);
            effect.style.overflow = Overflow.Visible;
            return effect;
        }

        if (type == "TextBox" || type == "Text" || type == "NameCtrl" || type == "TextOrEdit")
        {
            Label label = new Label();
            ClearLabelChrome(label);
            if (!string.IsNullOrEmpty(control.text))
                label.text = control.text;
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        VisualElement element = new VisualElement();
        element.pickingMode = type == "EditBox" || type == "ComboBox" || type == "TreeCtrl" || type == "MinimapCtrl"
            ? PickingMode.Position
            : PickingMode.Ignore;
        return element;
    }

    static void ClearChrome(Button button)
    {
        button.style.marginLeft = 0f;
        button.style.marginRight = 0f;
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
        // The panel theme's Button min size and grey slice grow past the extract
        // (Find at 47px, the minimap row, the lobby Start button).
        button.style.minWidth = 0f;
        button.style.minHeight = 0f;
        button.style.unityTextAlign = TextAnchor.MiddleCenter;
        button.style.whiteSpace = WhiteSpace.NoWrap;
    }

    static void ClearLabelChrome(Label label)
    {
        // Theme Label padding eats the last glyph when the extract baked an autosize width
        // (MinimapWnd "Quest Status" / "Current Position").
        label.style.marginLeft = 0f;
        label.style.marginRight = 0f;
        label.style.marginTop = 0f;
        label.style.marginBottom = 0f;
        label.style.paddingLeft = 0f;
        label.style.paddingRight = 0f;
        label.style.paddingTop = 0f;
        label.style.paddingBottom = 0f;
        label.style.minWidth = 0f;
        label.style.minHeight = 0f;
        label.style.whiteSpace = WhiteSpace.NoWrap;
    }

    /// <summary>
    /// The seven PetWnd / SummonedWnd bar textures whose xdat width is 0 because the window script sets
    /// the width at runtime (PetWnd.uc / SummonedWnd.uc Update*Bar → SetWindowSize). Other width-0
    /// textures (ChatWnd body, DialogBox / TradeWnd back, RadarWnd icons, TownMapTex) keep the
    /// parent-relative resolution.
    /// </summary>
    static bool IsScriptSizedBarTexture(string windowName, InterludeLayoutControl control)
    {
        if (control == null || (control.type ?? "") != "Texture" || control.width != 0f)
            return false;
        string name = control.name ?? "";
        if (windowName == "SummonedWnd")
            return name == "texHP" || name == "texMP";
        if (windowName == "PetWnd")
            return name == "texHP" || name == "texMP" || name == "texExp" || name == "texFatigue" || name == "texWeight";
        return false;
    }

    /// <summary>
    /// #2934: the shot captions txtHeadSoulShotCosume / txtHeadSpiritShotConsume are authored 60 px wide
    /// without autosize, so ApplyRect clips them (overflow Hidden). "Spiritshot Used" is slightly wider
    /// than 60 px and lost its last letter. Keep the authored 60 px box but let the caption draw past it,
    /// on one line; re-applied after every layout pass because ApplyRect restores Hidden each time.
    /// </summary>
    static void UnclipShotCaptions(VisualElement host, string windowName)
    {
        if (windowName != "PetWnd" && windowName != "SummonedWnd")
            return;
        foreach (string name in new[] { "txtHeadSoulShotCosume", "txtHeadSpiritShotConsume" })
        {
            VisualElement caption = host.Q<VisualElement>(name);
            if (caption == null)
                continue;
            caption.style.overflow = Overflow.Visible;
            caption.style.whiteSpace = WhiteSpace.NoWrap;
        }
    }

    static void ApplyRect(
        string windowName,
        InterludeLayoutControl control,
        VisualElement element,
        InterludeLayoutGeometry.Size size)
    {
        element.style.position = Position.Absolute;
        element.style.left = size.Left;
        element.style.top = size.Top;
        element.style.marginLeft = 0f;
        element.style.marginRight = 0f;
        element.style.marginTop = 0f;
        element.style.marginBottom = 0f;
        // StatusIconCtrl is the anchor the client fills with icons at runtime.
        // Keep the extracted size as the minimum and do not clamp icons added later.
        if ((control.type ?? "") == "StatusIconCtrl" && size.HasWidth && size.HasHeight && size.Width > 0f && size.Height > 0f)
        {
            element.style.minWidth = size.Width;
            element.style.minHeight = size.Height;
            element.style.overflow = Overflow.Visible;
            if (element.childCount == 0)
            {
                element.style.width = size.Width;
                element.style.height = size.Height;
            }

            return;
        }

        // xdat autosize=1: text may use the full measured box; maxWidth + Hidden + Label
        // padding was clipping "Quest Status" → "Quest Statu:". When an autosized TextBox also
        // stores width=0 / height=0 (e.g. TargetStatusWnd txtPledge / txtAlliance, PetWnd txtLvHead),
        // 0 means size-to-content rather than full parent height; stretching height to parentHeight
        // with MiddleLeft alignment pushed Clan/Ally below the 76 px TargetStatusWnd border.
        bool autosizeFlag = IsAutosizeControl(control);
        bool autoWidth = autosizeFlag && control.width == 0f;
        bool autoHeight = autosizeFlag && control.height == 0f;
        bool autosizeLayout = control.autosize == 1 || autoWidth || autoHeight;

        // PetWnd / SummonedWnd bars: authored width 0 resolves to the parent width (256), but the width is
        // set at runtime by PetWindow.SetBar. Neither stretch it to the parent nor reset it to 0 here.
        bool scriptSizedWidth = IsScriptSizedBarTexture(windowName, control);

        if (!scriptSizedWidth && autoWidth)
            element.style.width = StyleKeyword.Auto;
        else if (!scriptSizedWidth && size.HasWidth && size.Width > 0f)
            element.style.width = size.Width;
        else if (!scriptSizedWidth && control.width > -9000f && (!size.HasWidth || size.Width <= 0f))
        {
            LogOnce(
                "w:" + windowName + "/" + control.name,
                "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                "' width " + control.width + " resolved to " + size.Width + ".");
        }

        if (autoHeight)
            element.style.height = StyleKeyword.Auto;
        else if (size.HasHeight && size.Height > 0f)
            element.style.height = size.Height;
        else if (control.height > -9000f && (!size.HasHeight || size.Height <= 0f))
        {
            LogOnce(
                "h:" + windowName + "/" + control.name,
                "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                "' height " + control.height + " resolved to " + size.Height + ".");
        }

        // Lock the extracted box. A theme min-width larger than the control
        // pushes buttons outside the window and overlaps their labels.
        element.style.minWidth = 0f;
        element.style.minHeight = 0f;
        if ((control.type ?? "") == "EffectButton")
        {
            // NCEffectButton draws its glow outside the 32x32 face; a Hidden overflow would crop it.
            element.style.overflow = Overflow.Visible;
            element.style.maxWidth = StyleKeyword.Null;
            element.style.maxHeight = StyleKeyword.Null;
            return;
        }
        element.style.overflow = autosizeLayout ? Overflow.Visible : Overflow.Hidden;
        if (!scriptSizedWidth && !autosizeLayout && size.HasWidth && size.Width > 0f)
            element.style.maxWidth = size.Width;
        else if (!scriptSizedWidth)
            element.style.maxWidth = StyleKeyword.Null;
        if (!autosizeLayout && size.HasHeight && size.Height > 0f)
            element.style.maxHeight = size.Height;
        else
            element.style.maxHeight = StyleKeyword.Null;
    }

    static void BindTexturesOnce(string windowName, InterludeLayoutControl control, VisualElement element)
    {
        if (element.ClassListContains(TextureBoundClass))
            return;
        element.AddToClassList(TextureBoundClass);

        string type = control.type ?? "";
        if (type == "EffectButton")
        {
            // Hover highlight is the NCEffectButton strobe, not a pointer hover: only the pressed face is bound here.
            Stamp(element, control.texture, windowName, control.name, "normalTex");
            element.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            return;
        }

        bool bar = IsGaugeControl(type);
        if (bar)
        {
            Stamp(element, control.textureBack, windowName, control.name, "backTexture");
            VisualElement fill = new VisualElement();
            fill.name = control.name + "__fill";
            fill.AddToClassList("l2-bar-percent-fill");
            fill.pickingMode = PickingMode.Ignore;
            fill.style.position = Position.Absolute;
            fill.style.left = 0f;
            fill.style.top = 0f;
            fill.style.height = Length.Percent(100f);
            fill.style.width = Length.Percent(100f);
            Stamp(fill, control.texture, windowName, control.name, "foreTexture");
            element.Add(fill);

            Label label = new Label(control.text ?? "");
            label.name = control.name + "__text";
            label.AddToClassList("bar-label");
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.top = 0f;
            label.style.right = 0f;
            label.style.bottom = 0f;
            InterludeHudGaugeBarLabelStyle.Apply(label);
            element.Add(label);

            return;
        }

        Stamp(element, control.texture, windowName, control.name, "texture");
        if (!string.IsNullOrEmpty(control.texturePushed) && type != "TabButton")
        {
            Texture2D normal = LoadTexture(control.texture, windowName, control.name, "texture");
            Texture2D pushed = LoadTexture(control.texturePushed, windowName, control.name, "pushedTex");
            Texture2D highlight = string.IsNullOrEmpty(control.textureHighlight)
                ? null
                : LoadTexture(control.textureHighlight, windowName, control.name, "highlightTex");
            if (normal != null && pushed != null)
            {
                if (highlight != null)
                {
                    element.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        element.style.backgroundImage = new StyleBackground(highlight);
                    });
                    element.RegisterCallback<PointerLeaveEvent>(_ =>
                    {
                        element.style.backgroundImage = new StyleBackground(normal);
                    });
                }

                element.RegisterCallback<PointerDownEvent>(_ =>
                {
                    element.style.backgroundImage = new StyleBackground(pushed);
                });
                element.RegisterCallback<PointerUpEvent>(_ =>
                {
                    element.style.backgroundImage = new StyleBackground(normal);
                });
            }
        }

        if (element is Label || element is Button)
            ApplyTextStyle(windowName, control, element);
    }

    static void ApplyTextStyle(string windowName, InterludeLayoutControl control, VisualElement element)
    {
        string fontResource = null;
        if (control.fontType == -9999)
            fontResource = DefaultFontResource;
        else if (InterludeFontTypeTable.TryGetResourcesFontPath(control.fontType, out string typed))
            fontResource = typed;
        else
            Debug.LogError(InterludeFontTypeTable.FormatMissingFontTypeError(control.fontType));

        if (!string.IsNullOrEmpty(fontResource))
        {
            Font font = Resources.Load<Font>(fontResource);
            if (font == null)
            {
                LogOnce(
                    "font-missing:" + fontResource,
                    "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                    "' font resource '" + fontResource + "' did not load.");
            }
            else
            {
                element.style.unityFont = font;
            }
        }

        if (!string.IsNullOrEmpty(control.fontColor))
        {
            Color color;
            if (!TryParseColor(control.fontColor, out color))
            {
                Debug.LogError(
                    "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                    "' fontColor '" + control.fontColor + "' is not a hex color.");
            }
            else
            {
                element.style.color = color;
            }
        }
        else if (element is Button)
        {
            // xdat buttons often omit fontColor; UITK theme defaults to dark-on-dark.
            // Interlude button labels match the common HUD light grey (#DCDCDC).
            Color color;
            if (TryParseColor("#FFDCDCDC", out color))
                element.style.color = color;
        }
        else if (control.type == "NameCtrl" && element is Label nameLabel)
        {
            InterludeHudNameStyle.Apply(nameLabel);
        }

        // TextBox height 12 is the Tahoma 9 line. Autosized TextBoxes with height 0
        // (TargetStatusWnd txtPledge/txtAlliance, PetWnd/SummonedWnd txtLvHead) use the same 9 px
        // face; the default 14 px face overflows the autosized box and 16 px row pitch.
        if ((control.height > 0f && control.height < 40f)
            || (IsAutosizeControl(control) && control.height == 0f))
            element.style.fontSize = 9f;

        if (string.IsNullOrEmpty(control.textAlign) || control.textAlign == "Undefined")
            return;
        if (control.textAlign == "Center")
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
        else if (control.textAlign == "Left")
            element.style.unityTextAlign = TextAnchor.MiddleLeft;
        else if (control.textAlign == "Right")
            element.style.unityTextAlign = TextAnchor.MiddleRight;
        else
        {
            Debug.LogError(
                "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                "' textAlign '" + control.textAlign + "' is not an extracted alignment.");
        }
    }

    static void Stamp(VisualElement element, string path, string windowName, string controlName, string slot)
    {
        Texture2D texture = LoadTexture(path, windowName, controlName, slot);
        if (texture == null)
            return;
        element.style.backgroundImage = new StyleBackground(texture);
        element.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        element.style.backgroundColor = Color.clear;
        // An xdat texture is one quad over the control rect (Stretch/Tile/Normal are handled by
        // ApplyTextureRegion). A stylesheet 9-slice on the same element (.l2-button: 15 px on every
        // edge) cut a 23 px BigButton into 15+15 caps and drew the lobby faces outside their frames.
        element.style.unitySliceLeft = 0;
        element.style.unitySliceRight = 0;
        element.style.unitySliceTop = 0;
        element.style.unitySliceBottom = 0;
    }

    /// <summary>
    /// Window <c>backTex</c> after <see cref="Stamp"/>: when the atlas is larger than the
    /// window (padded UTX), paint at texture pixel size from the top-left (xdat Normal),
    /// cropped by the window — do not StretchToFill the empty pad.
    /// </summary>
    static void ApplyWindowBackTex(VisualElement host, float windowWidth, float windowHeight, float offsetY)
    {
        if (host == null || windowWidth <= 0f || windowHeight <= 0f)
            return;
        StyleBackground bg = host.style.backgroundImage;
        Texture2D texture = bg.value.texture;
        if (texture == null)
            return;
        if (texture.width <= windowWidth && texture.height <= windowHeight && offsetY == 0f)
            return;
        host.style.overflow = Overflow.Hidden;
        host.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
        SetBackground(host, texture.width, texture.height, 0f, offsetY, false, false);
    }

    /// <summary>
    /// TextureCtrl draw rule from the xdat (<c>texType</c> + source rectangle u/v/uSize/vSize), per control:
    /// <list type="bullet">
    /// <item>Stretch: the source rectangle is stretched over the control (StatusWnd: a 16x76 art in a 16x128 texture).</item>
    /// <item>Tile: the source rectangle repeats over the control from its top-left (TargetStatusWnd plate: a 19x46
    /// cap in a padded 32x64 texture, a 16-wide strip across 128 px, a 126-high rectangle in a 128-high texture).</item>
    /// <item>Normal: the texture is drawn at its own size from the top-left, cropped by the control; only applied when
    /// the texture is larger than the control, otherwise the control keeps the plain stretch.</item>
    /// </list>
    /// Buttons and other stamped controls without <c>texType</c> still get Normal when the UTX is padded
    /// (MinimapWnd <c>btn1_normal</c> 128×32 into a 76×23 button — StretchToFill squeezes the face and floats the label).
    /// A rectangle that does not fit its texture is reported once and left stretched.
    /// </summary>
    static void ApplyTextureRegion(
        string windowName,
        InterludeLayoutControl control,
        VisualElement element,
        InterludeLayoutGeometry.Size size)
    {
        Texture2D texture = element.style.backgroundImage.value.texture;
        if (texture == null || !size.HasWidth || !size.HasHeight || size.Width <= 0f || size.Height <= 0f)
            return;

        string type = control.type ?? "";
        float texW = texture.width;
        float texH = texture.height;
        float width = size.Width;
        float height = size.Height;

        if (type != "Texture" || string.IsNullOrEmpty(control.texType))
        {
            // StatusBar / BarCtrl / Progress fill is a child already sized to the bar; do not Normal-crop the track.
            if (IsGaugeControl(type))
                return;
            ApplyOversizedStampNormal(element, texW, texH, width, height);
            return;
        }

        float regionW = control.uvW > 0f ? control.uvW : texW;
        float regionH = control.uvH > 0f ? control.uvH : texH;
        if (control.uvU < 0f || control.uvV < 0f || control.uvU + regionW > texW || control.uvV + regionH > texH)
        {
            LogOnceWarning(
                "uv:" + windowName + "/" + control.name,
                "[InterludeLayout] window '" + windowName + "' control '" + control.name + "' source rectangle " +
                control.uvU + "," + control.uvV + " " + regionW + "x" + regionH + " does not fit texture '" +
                control.texture + "' (" + texW + "x" + texH + "); drawn stretched.");
            return;
        }

        bool fullTexture = control.uvU == 0f && control.uvV == 0f && regionW == texW && regionH == texH;
        if (control.texType == "Stretch")
        {
            if (fullTexture)
            {
                // xdat Stretch of the whole texture fits it to the control box and crops the overflow.
                // StretchToFill (the Stamp default) squashes padded UTX art instead (Trade_Back
                // 256×512 into a 256×451 face, Calculate12_back 512×128 into a 306×128 body).
                float fit = width / texW;
                SetBackground(element, texW * fit, texH * fit, 0f, 0f, false, false);
                return;
            }
            float sx = width / regionW;
            float sy = height / regionH;
            SetBackground(element, texW * sx, texH * sy, -control.uvU * sx, -control.uvV * sy, false, false);
        }
        else if (control.texType == "Tile")
        {
            bool repeatX = width > regionW + 0.5f;
            bool repeatY = height > regionH + 0.5f;
            if ((repeatX && regionW != texW) || (repeatY && regionH != texH))
            {
                LogOnceWarning(
                    "tile:" + windowName + "/" + control.name,
                    "[InterludeLayout] window '" + windowName + "' control '" + control.name +
                    "' tiles a sub-rectangle of its texture; the tile repeats the whole texture instead.");
            }
            // Exact 1:1 face with no repeat — StretchToFill from Stamp is already correct.
            if (fullTexture && !repeatX && !repeatY && width == texW && height == texH)
                return;
            // Padded UTX Tile (TargetStatusWnd BackTex3 19×46 in 32×64): Stamp left StretchToFill,
            // which squashes the right cap and hides the gold/silver edge. Paint at texel size and crop.
            SetBackground(element, texW, texH, -control.uvU, -control.uvV, repeatX, repeatY);
        }
        else if (control.texType == "Normal")
        {
            if (texW <= width && texH <= height)
                return;
            SetBackground(element, texW, texH, -control.uvU, -control.uvV, false, false);
        }
    }

    /// <summary>
    /// Interlude Normal for a stamped face: paint the texture at 1:1 from the top-left and crop with the control.
    /// </summary>
    static void ApplyOversizedStampNormal(
        VisualElement element, float texW, float texH, float width, float height)
    {
        if (texW <= width + 0.5f && texH <= height + 0.5f)
            return;
        SetBackground(element, texW, texH, 0f, 0f, false, false);
    }

    /// <summary>
    /// Pixel-sized background with crop. Clears Stamp's StretchToFill — otherwise a padded
    /// UTX (BackTex3, MapBack, btn1_normal) is squashed into the control and the bevel vanishes.
    /// </summary>
    static void SetBackground(
        VisualElement element, float sizeX, float sizeY, float offsetX, float offsetY, bool repeatX, bool repeatY)
    {
        element.style.overflow = Overflow.Hidden;
        element.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
        element.style.backgroundSize = new BackgroundSize(new Length(sizeX), new Length(sizeY));
        element.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(offsetX));
        element.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(offsetY));
        element.style.backgroundRepeat = new BackgroundRepeat(repeatX ? Repeat.Repeat : Repeat.NoRepeat, repeatY ? Repeat.Repeat : Repeat.NoRepeat);
    }

    static bool TryParseColor(string hex, out Color color)
    {
        color = default(Color);
        if (string.IsNullOrEmpty(hex) || hex[0] != '#')
            return false;
        string body = hex.Substring(1);
        if (body.Length != 6 && body.Length != 8)
            return false;
        int offset = body.Length == 8 ? 2 : 0;
        byte alpha = 255;
        if (body.Length == 8 && !byte.TryParse(body.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out alpha))
            return false;
        byte red;
        byte green;
        byte blue;
        if (!byte.TryParse(body.Substring(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out red))
            return false;
        if (!byte.TryParse(body.Substring(offset + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out green))
            return false;
        if (!byte.TryParse(body.Substring(offset + 4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out blue))
            return false;
        color = new Color32(red, green, blue, alpha);
        return true;
    }

    static InterludeLayoutControl FindControl(string windowName, string controlName)
    {
        InterludeLayoutWindow window = Find(windowName);
        if (window == null || window.controls == null)
            return null;
        for (int i = 0; i < window.controls.Length; i++)
        {
            if (window.controls[i].name == controlName)
                return window.controls[i];
        }

        Debug.LogError(
            "[InterludeLayout] window '" + windowName + "' control '" + controlName +
            "' is not in '" + ResourcesKey + "'.");
        return null;
    }

    static InterludeLayoutWindow Find(string windowName)
    {
        EnsureLoaded();
        if (_byName == null)
            return null;
        InterludeLayoutWindow window;
        if (_byName.TryGetValue(windowName, out window))
            return window;
        Debug.LogError(
            "[InterludeLayout] window '" + windowName +
            "' is not in '" + ResourcesKey + "'.");
        return null;
    }

    static void EnsureLoaded()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;
        TextAsset asset = Resources.Load<TextAsset>(ResourcesKey);
        if (asset == null)
        {
            Debug.LogError(
                "[InterludeLayout] missing layout asset Resources key '" + ResourcesKey +
                "' (generated from l2-unity/docs/ui-original).");
            return;
        }

        _file = JsonUtility.FromJson<InterludeLayoutFile>(asset.text);
        if (_file == null || _file.windows == null || _file.windows.Length == 0)
        {
            Debug.LogError("[InterludeLayout] layout asset '" + ResourcesKey + "' has no windows.");
            _file = null;
            return;
        }

        _byName = new Dictionary<string, InterludeLayoutWindow>();
        for (int i = 0; i < _file.windows.Length; i++)
        {
            InterludeLayoutWindow window = _file.windows[i];
            if (window == null || string.IsNullOrEmpty(window.name))
            {
                Debug.LogError("[InterludeLayout] layout asset '" + ResourcesKey + "' has a window with no name.");
                continue;
            }

            _byName[window.name] = window;
        }
    }

    static void LogOnce(string key, string message)
    {
        if (_logged.Contains(key))
            return;
        _logged.Add(key);
        Debug.LogError(message);
    }

    static void LogOnceWarning(string key, string message)
    {
        if (_logged.Contains(key))
            return;
        _logged.Add(key);
        Debug.LogWarning(message);
    }

    static Texture2D LoadTexture(string path, string windowName, string controlName, string slot)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        return L2UiResources.LoadTexture(path);
    }
}
