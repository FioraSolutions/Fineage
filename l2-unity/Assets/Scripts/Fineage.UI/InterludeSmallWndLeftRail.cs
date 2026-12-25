using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude SmallWnd vertical frame rail.
///
/// In the original client this rail is <b>not</b> an xdat control and there is no per-window rail
/// texture. <c>StatusWnd</c>, <c>TargetStatusWnd</c> and <c>AbnormalStatusWnd</c> all author their
/// plate inset from the left edge and leave the root <c>backTex</c> empty; the 12 px column left of
/// the plate is drawn by the engine window frame. <c>AbnormalStatusWnd.uc</c> says so outright:
/// <c>SetFrameSize("AbnormalStatusWnd", 12, rectWnd.nHeight)</c> — the script asks the client for a
/// 12 px frame, it never creates a control. That is why every one of these windows shows the same
/// chrome, and why the HUD panels built from UXML must reuse it instead of inventing their own.
///
/// The frame art is the same three-piece title strip
/// (<c>FrameBackLeft</c> + <c>FrameBackMid</c> + <c>FrameBackRight</c>) that
/// <see cref="InterludeWindowTitleChrome"/> paints across the top of a window. Laid vertically it
/// keeps the authored bevel along the rail and puts the gold frame corner at both ends: the strip is
/// rotated -90°, so the strip's left end (whose leftmost 4 px are gold) lands at the rail's bottom and
/// the strip's right end (whose rightmost 4 px are gold) at the rail's top.
///
/// <c>BackTex3</c> is the plate's right end cap and has the gold expand chevron baked into its own
/// pixels; mirroring it onto the left edge painted a second gold chevron into the gutter, so the rail
/// never borrows that texture.
///
/// Gutter width and rail height are never hardcoded: XDAT windows pass the extracted inset and the
/// resolved plate height, and UXML hosts (skillbar, buff tray) attach the rail so it tracks their live
/// height through <see cref="Attach"/>.
/// </summary>
public static class InterludeSmallWndLeftRail
{
    public const string ElementName = "SmallWndLeftRail";
    public const string BandName = "SmallWndLeftRailBand";
    public const string TopCapName = "SmallWndLeftRailTopCap";
    public const string BottomCapName = "SmallWndLeftRailBottomCap";
    public const string BodyName = "SmallWndLeftRailBody";
    public const string TopElementName = "SmallWndTopRail";
    public const string TopBandName = "SmallWndTopRailBand";
    public const string LeftCapName = "SmallWndTopRailLeftCap";
    public const string RightCapName = "SmallWndTopRailRightCap";
    public const string TopBodyName = "SmallWndTopRailBody";

    /// <summary>Frame chrome gold corner — the title strip's right cap.</summary>
    public const string TopCapTexturePath = "Data/UI/Frame/Interlude/FrameBackRight";

    /// <summary>Frame chrome blue bevel, the same texture the title bar stretches.</summary>
    public const string ChromeTexturePath = "Data/UI/Frame/Interlude/FrameBackMid";

    /// <summary>Frame chrome gold corner — the title strip's left cap.</summary>
    public const string BottomCapTexturePath = "Data/UI/Frame/Interlude/FrameBackLeft";

    /// <summary>
    /// FrameBack is authored as a 16×32 UTX whose top 20 rows are the bevel (outer dark line,
    /// bright highlight, blue body). Those rows are the rail's depth axis; the transparent pad
    /// below row 20 is never sampled.
    /// </summary>
    public const float BevelDepth = 20f;

    /// <summary>
    /// Length of one gold-capped end of the strip: the authored 4 px gold corner inside
    /// <c>FrameBackLeft</c> (its columns 0..3) and <c>FrameBackRight</c> (its columns 12..15).
    /// The retail TargetStatusWnd rail is 46 px tall with a ~4 px gold band at each end and the blue
    /// body between them, so the cap is those 4 authored columns drawn 1:1 — stretching them over
    /// 16 px turns the corner into a washed-out smear.
    /// </summary>
    public const float CapLength = 4f;

    /// <summary>
    /// Interlude SmallWnd HUD gutters: plates and controls start at <c>x = 12</c> and the column to
    /// their left is the native <c>NCFrameWnd</c> vertical rail.
    /// </summary>
    public const float StandardGutterWidthPx = 12f;


    /// <summary>
    /// Paints the vertical frame rail of <paramref name="inset"/> px at <paramref name="left"/>
    /// inside <paramref name="bodyHost"/>, <paramref name="length"/> px tall.
    /// <para>
    /// <paramref name="left"/> is explicit because the two hosts differ: an inset body group sits at
    /// <c>x = 12</c> inside the window, so its rail starts at <c>-12</c> to reach the window edge,
    /// while a window root already is the edge and starts at <c>0</c>.
    /// </para>
    /// Returns the rail, or null after a concrete error naming the missing texture.
    /// </summary>
    public static VisualElement Ensure(
        VisualElement bodyHost,
        float left,
        float inset,
        float length,
        string context)
    {
        if (bodyHost == null)
        {
            Debug.LogError("[InterludeSmallWndRail] '" + context + "' has no body host for the left rail.");
            return null;
        }

        if (inset <= 0f)
            return null;

        RailTextures textures;
        if (!TryLoadTextures(context, out textures))
            return null;

        VisualElement rail = PrepareRail(bodyHost, context);
        if (rail == null)
            return null;

        if (length <= 0f)
            return null;

        PaintRail(rail, textures, left, inset, length);
        // An XDAT plate has a fixed extracted height, but the same rail serves hosts that size
        // themselves later (the buff tray). Re-paint when the host's real height differs from what the
        // extract predicted, so the gold bottom cap never floats mid-panel. The inset here is the
        // extracted gutter and does not follow the host: this host does not own its edge.
        TrackHostBox(rail, bodyHost, textures, new RailBox(left, inset, ownsEdge: false));
        return rail;
    }

    /// <summary>
    /// Same rail, but sized from the host's live geometry instead of a layout-time measurement.
    /// HUD panels built from UXML (skillbar drag column, buff tray) have no extracted plate height:
    /// their height depends on how many slots or buffs are visible, so a frozen 26 px rail would leave
    /// the gold bottom cap floating mid-panel. The rail re-applies its geometry whenever the host
    /// resizes, which is what the engine frame does for the real windows.
    /// </summary>
    /// <param name="ownsEdge">
    /// True when the host's own width IS the gutter (the skillbar drag column and the buff tray: the
    /// rail fills their edge). False when the host is a window root that merely starts at the edge and
    /// can be much wider than the strip (<c>StatusWnd</c>'s root spans the whole window).
    /// </param>
    public static VisualElement Attach(
        VisualElement bodyHost,
        float left,
        float inset,
        string context,
        bool ownsEdge)
    {
        if (bodyHost == null)
        {
            Debug.LogError("[InterludeSmallWndRail] '" + context + "' has no host for the vertical rail.");
            return null;
        }

        RailTextures textures;
        if (!TryLoadTextures(context, out textures))
            return null;

        VisualElement rail = PrepareRail(bodyHost, context);
        if (rail == null)
            return null;

        if (inset <= 0f && !ownsEdge)
        {
            Debug.LogError(
                "[InterludeSmallWndRail] '" + context + "' rail inset is zero; the rail cannot know " +
                "the strip it must cover.");
            return null;
        }

        // When the host owns its edge the width may not be laid out yet, so the rail is placed now and
        // the box tracker re-paints it with the real gutter; otherwise the inset is already final.
        var box = new RailBox(left, inset, ownsEdge);
        PaintRail(rail, textures, left, inset, ResolveHostLength(bodyHost));
        TrackHostBox(rail, bodyHost, textures, box);
        return rail;
    }

    /// <summary>
    /// Paints the horizontal 12 px top frame rail for vertical Interlude HUD windows
    /// (<c>unk114 == 3</c>, e.g. <c>ShortcutWndVertical</c>) using the same three-piece
    /// <c>FrameBackLeft</c> + <c>FrameBackMid</c> + <c>FrameBackRight</c> title strip unrotated.
    /// </summary>
    public static VisualElement AttachTopRail(
        VisualElement bodyHost,
        float width,
        float height,
        string context)
    {
        if (bodyHost == null)
        {
            Debug.LogError("[InterludeSmallWndRail] '" + context + "' has no host for the top rail.");
            return null;
        }

        RailTextures textures;
        if (!TryLoadTextures(context, out textures))
            return null;

        float resolvedHeight = height > 0f ? height : StandardGutterWidthPx;
        float resolvedWidth = width > 0f ? width : ResolveHostWidth(bodyHost);

        VisualElement rail = bodyHost.Q<VisualElement>(TopElementName);
        if (rail == null)
        {
            rail = new VisualElement { name = TopElementName };
            rail.pickingMode = PickingMode.Ignore;
            rail.AddToClassList("il-xdat");
        }

        if (rail.parent != bodyHost || bodyHost.IndexOf(rail) != 0)
        {
            rail.RemoveFromHierarchy();
            bodyHost.Insert(0, rail);
        }

        VisualElement band = rail.Q<VisualElement>(TopBandName);
        if (band == null)
        {
            band = new VisualElement { name = TopBandName };
            band.pickingMode = PickingMode.Ignore;
            rail.Add(band);
        }

        EnsureSlice(band, LeftCapName);
        EnsureSlice(band, TopBodyName);
        EnsureSlice(band, RightCapName);

        PaintTopRail(rail, textures, resolvedWidth, resolvedHeight);
        bodyHost.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            float w = evt.newRect.width > 0f ? evt.newRect.width : resolvedWidth;
            float h = evt.newRect.height > 0f ? evt.newRect.height : resolvedHeight;
            PaintTopRail(rail, textures, w, h);
        });
        return rail;
    }

    static float ResolveHostWidth(VisualElement bodyHost)
    {
        float resolved = bodyHost.resolvedStyle.width;
        if (!float.IsNaN(resolved) && resolved > 0f)
            return resolved;

        Length declared = bodyHost.style.width.value;
        if (declared.unit == LengthUnit.Pixel && declared.value > 0f)
            return declared.value;

        return 0f;
    }

    static void PaintTopRail(VisualElement rail, RailTextures textures, float width, float height)
    {
        VisualElement band = rail.Q<VisualElement>(TopBandName);
        if (band == null)
            return;

        if (width <= 0f || height <= 0f)
        {
            rail.style.display = DisplayStyle.None;
            return;
        }

        rail.style.display = DisplayStyle.Flex;
        ResetBox(rail);
        rail.style.position = Position.Absolute;
        rail.style.left = 0f;
        rail.style.top = 0f;
        rail.style.width = width;
        rail.style.height = height;
        rail.style.backgroundColor = Color.clear;
        rail.style.backgroundImage = StyleKeyword.None;
        rail.style.overflow = Overflow.Hidden;

        ResetBox(band);
        band.style.position = Position.Absolute;
        band.style.left = 0f;
        band.style.top = 0f;
        band.style.width = width;
        band.style.height = BevelDepth;
        band.style.backgroundColor = Color.clear;
        band.style.backgroundImage = StyleKeyword.None;
        band.style.overflow = Overflow.Hidden;

        float cap = Mathf.Min(CapLength, width * 0.5f);
        VisualElement leftCap = band.Q<VisualElement>(LeftCapName);
        VisualElement rightCap = band.Q<VisualElement>(RightCapName);
        VisualElement body = band.Q<VisualElement>(TopBodyName);

        float bodyWidth = Mathf.Max(0f, width - (cap * 2f));
        StyleTopSlice(leftCap, textures.BottomCap, 0f, cap, BevelDepth, 0f);
        StyleTopSlice(body, textures.Body, cap, bodyWidth, BevelDepth, 0f);
        StyleTopSlice(rightCap, textures.TopCap, width - cap, cap, BevelDepth, -(textures.TopCap.width - cap));
    }

    static void StyleTopSlice(
        VisualElement slice,
        Texture2D texture,
        float left,
        float width,
        float height,
        float bgOffsetX)
    {
        if (slice == null)
            return;

        ResetBox(slice);
        slice.style.position = Position.Absolute;
        slice.style.left = left;
        slice.style.top = 0f;
        slice.style.width = width;
        slice.style.height = height;
        slice.style.overflow = Overflow.Hidden;
        slice.style.backgroundColor = Color.clear;
        slice.style.backgroundImage = new StyleBackground(texture);
        slice.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        if (Mathf.Approximately(bgOffsetX, 0f) && width > texture.width)
        {
            slice.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Pixels(texture.height));
            slice.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left);
        }
        else
        {
            slice.style.backgroundSize = new BackgroundSize(Length.Pixels(texture.width), Length.Pixels(texture.height));
            slice.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, Length.Pixels(bgOffsetX));
        }
        slice.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
    }

    /// <summary>
    /// Live height of the host, falling back to its resolved style before the first layout pass.
    /// A UXML host that has not been laid out yet reports <c>NaN</c> from <c>resolvedStyle</c>; the
    /// rail still needs its geometry so the first frame shows the gold caps instead of an empty edge.
    /// </summary>
    static float ResolveHostLength(VisualElement bodyHost)
    {
        float resolved = bodyHost.resolvedStyle.height;
        if (!float.IsNaN(resolved) && resolved > 0f)
            return resolved;

        Length declared = bodyHost.style.height.value;
        if (declared.unit == LengthUnit.Pixel && declared.value > 0f)
            return declared.value;

        return 0f;
    }

    /// <summary>The three FrameBack pieces the vertical strip is composited from.</summary>
    public struct RailTextures
    {
        public Texture2D TopCap;
        public Texture2D Body;
        public Texture2D BottomCap;
    }

    static bool TryLoadTextures(string context, out RailTextures textures)
    {
        textures = default;
        textures.TopCap = Resources.Load<Texture2D>(TopCapTexturePath);
        textures.Body = Resources.Load<Texture2D>(ChromeTexturePath);
        textures.BottomCap = Resources.Load<Texture2D>(BottomCapTexturePath);
        if (textures.TopCap != null && textures.Body != null && textures.BottomCap != null)
            return true;

        Debug.LogError(
            "[InterludeSmallWndRail] '" + context + "' frame chrome textures '" +
            TopCapTexturePath + "', '" + ChromeTexturePath + "', '" + BottomCapTexturePath +
            "' did not load; left rail stays unpainted.");
        return false;
    }

    static VisualElement PrepareRail(VisualElement bodyHost, string context)
    {
        VisualElement rail = bodyHost.Q<VisualElement>(ElementName);
        if (rail == null)
        {
            rail = new VisualElement { name = ElementName };
            rail.pickingMode = PickingMode.Ignore;
            rail.AddToClassList("il-xdat");
        }

        // The rail stands on the window's left edge, outside the body group's box, and is painted
        // first so the plate pieces cover it if they ever overlap.
        if (rail.parent != bodyHost || bodyHost.IndexOf(rail) != 0)
        {
            rail.RemoveFromHierarchy();
            bodyHost.Insert(0, rail);
        }

        VisualElement band = rail.Q<VisualElement>(BandName);
        if (band == null)
        {
            band = new VisualElement { name = BandName };
            band.pickingMode = PickingMode.Ignore;
            rail.Add(band);
        }

        EnsureSlice(band, TopCapName);
        EnsureSlice(band, BottomCapName);
        EnsureSlice(band, BodyName);
        return rail;
    }

    static void PaintRail(
        VisualElement rail,
        RailTextures textures,
        float left,
        float inset,
        float length)
    {
        VisualElement band = rail.Q<VisualElement>(BandName);
        if (band == null)
            return;

        if (length <= 0f)
        {
            // Nothing measured yet: keep the rail invisible instead of stacking a zero-length strip.
            rail.style.display = DisplayStyle.None;
            return;
        }

        rail.style.display = DisplayStyle.Flex;

        // An XDAT body group sits at x = 12 and its rail starts at -12, i.e. outside the host's box:
        // that host must not crop it. A host whose rail fills its own edge (skillbar drag area, buff
        // tray) keeps its clipping so the rail stays inside the panel.
        if (left < 0f)
            rail.parent.style.overflow = Overflow.Visible;

        ResetBox(rail);
        rail.style.position = Position.Absolute;
        rail.style.left = left;
        rail.style.top = 0f;
        rail.style.width = inset;
        rail.style.height = length;
        rail.style.backgroundColor = Color.clear;
        rail.style.backgroundImage = StyleKeyword.None;
        // Crops the band to the gutter: only the outer <inset> px of the rotated strip are visible.
        rail.style.overflow = Overflow.Hidden;

        ResetBox(band);
        band.style.position = Position.Absolute;
        band.style.width = length;
        band.style.height = BevelDepth;
        // Rotating about the band centre: place it so the rotated strip starts at the gutter origin.
        band.style.left = (BevelDepth * 0.5f) - (length * 0.5f);
        band.style.top = (length * 0.5f) - (BevelDepth * 0.5f);
        band.style.backgroundColor = Color.clear;
        band.style.backgroundImage = StyleKeyword.None;
        band.style.overflow = Overflow.Visible;
        band.style.rotate = new Rotate(new Angle(-90f, AngleUnit.Degree));

        float cap = Mathf.Min(CapLength, length * 0.5f);
        VisualElement topCap = band.Q<VisualElement>(TopCapName);
        VisualElement bottomCap = band.Q<VisualElement>(BottomCapName);
        VisualElement body = band.Q<VisualElement>(BodyName);

        // The band is rotated -90°, so the strip's authored left end lands at the rail's bottom and
        // its right end at the rail's top. FrameBackLeft carries the gold corner in its own leftmost
        // columns, FrameBackRight in its rightmost, so each piece keeps the gold at the rail end it
        // already owns — no mirrored cap, no second chevron.
        PaintSlice(bottomCap, textures.BottomCap, 0f, cap, anchorToFarEnd: false, fillSpan: false);
        // The body must cover the whole span between the caps. It used to be painted at the mid
        // texture's own 16 px width and clipped, so on a 46 px plate only the first 16 px carried the
        // bevel and the remaining 22 stayed transparent — the see-through "hole" between the two gold
        // caps. FrameBackMid is column-uniform (all 16 columns are the identical 20 row bevel), so
        // painting it across the span is pixel-identical to tiling it, and it is exactly what
        // InterludeWindowTitleChrome does with this same texture across the top of a window.
        PaintSlice(body, textures.Body, cap, length - (cap * 2f), anchorToFarEnd: false, fillSpan: true);
        PaintSlice(topCap, textures.TopCap, length - cap, cap, anchorToFarEnd: true, fillSpan: false);
    }

    /// <summary>
    /// Keeps the rail in sync with the host's live box.
    /// <para>
    /// The length axis places the gold caps; the width axis is the gutter the rail is painted into.
    /// On a host that owns its edge (<see cref="RailBox.OwnsEdge"/>: the skillbar drag gutter, the
    /// buff tray) the gutter IS the host's own width, and that width only exists after layout — the
    /// skillbar builds its slots after the chrome is painted. Reading it once froze the first, narrower
    /// number and left an uncovered strip between the rail and the plate: the ~5 px gap on the
    /// shortcut bar. An XDAT host pins its rail to an extracted inset instead and must keep it.
    /// </para>
    /// </summary>
    static void TrackHostBox(
        VisualElement rail,
        VisualElement bodyHost,
        RailTextures textures,
        RailBox box)
    {
        if (rail.userData is BoxTracker)
            return;

        var tracker = new BoxTracker
        {
            Gutter = box,
            Width = box.Inset,
            Height = ResolveHostLength(bodyHost),
        };
        rail.userData = tracker;

        bodyHost.RegisterCallback<GeometryChangedEvent>(evt =>
        {
            if (tracker.Inside)
                return;

            float height = evt.newRect.height;
            // On an edge-owning host the drag gutter is the host's own width; elsewhere the inset was
            // measured from the original and must not follow the host's box.
            RailBox box = tracker.Gutter;
            float gutter = box.OwnsEdge ? evt.newRect.width : box.Inset;

            if (!TryAdvance(tracker, gutter, height, out _))
                return;

            tracker.Inside = true;
            try
            {
                PaintRail(rail, textures, box.Left, tracker.Width, tracker.Height);
            }
            finally
            {
                tracker.Inside = false;
            }
        });
    }

    /// <summary>What a host hands the rail once: the strip offset, its inset, and who owns its width.</summary>
    readonly struct RailBox
    {
        public RailBox(float left, float inset, bool ownsEdge)
        {
            Left = left;
            Inset = inset;
            OwnsEdge = ownsEdge;
        }

        /// <summary>Offset of the rail inside its host; negative when it starts outside the host's box.</summary>
        public readonly float Left;

        /// <summary>Gutter width (depth of the visible strip) as measured when the rail was attached.</summary>
        public readonly float Inset;

        /// <summary>
        /// True when the host's own width supplies the inset (a UXML panel edge). False when the inset
        /// was extracted from the original and the host may be wider than the strip it needs.
        /// </summary>
        public readonly bool OwnsEdge;
    }

    /// <summary>Decides whether a geometry change needs a repaint, and records the new box.</summary>
    static bool TryAdvance(BoxTracker tracker, float gutterWidth, float height, out bool repaint)
    {
        repaint = false;
        if (tracker == null)
            return false;

        bool widthChanged = gutterWidth > 0f && !Mathf.Approximately(gutterWidth, tracker.Width);
        bool heightChanged = height > 0f && !Mathf.Approximately(height, tracker.Height);
        if (!widthChanged && !heightChanged)
            return false;

        if (widthChanged)
            tracker.Width = gutterWidth;
        if (heightChanged)
            tracker.Height = height;
        repaint = true;
        return true;
    }

    /// <summary>
    /// Test seam for <see cref="TryAdvance"/>: does a host whose drag gutter and height go from one
    /// pair to another need the rail repainted? Split out because a <see cref="GeometryChangedEvent"/>
    /// only fires inside a live panel, so edit-mode tests exercise the rule instead of the callback.
    /// </summary>
    public static bool NeedsRepaint(float fromGutter, float fromHeight, float toGutter, float toHeight)
    {
        var box = new RailBox(0f, fromGutter, ownsEdge: true);
        var tracker = new BoxTracker
        {
            Gutter = box,
            Width = fromGutter,
            Height = fromHeight,
        };
        return TryAdvance(tracker, toGutter, toHeight, out _);
    }

    sealed class BoxTracker
    {
        /// <summary>What the rail was attached with; the callback needs the offset and ownership.</summary>
        public RailBox Gutter;

        /// <summary>Gutter width last painted, i.e. the depth of the visible strip.</summary>
        public float Width;
        public float Height;
        public bool Inside;
    }

    static VisualElement EnsureSlice(VisualElement band, string name)
    {
        VisualElement slice = band.Q<VisualElement>(name);
        if (slice == null)
        {
            slice = new VisualElement { name = name };
            slice.pickingMode = PickingMode.Ignore;
            band.Add(slice);
        }

        ResetBox(slice);
        slice.style.position = Position.Absolute;
        slice.style.top = 0f;
        slice.style.height = BevelDepth;
        return slice;
    }

    static void PaintSlice(
        VisualElement slice,
        Texture2D texture,
        float left,
        float width,
        bool anchorToFarEnd,
        bool fillSpan)
    {
        if (slice == null)
            return;

        if (width <= 0f || texture == null)
        {
            slice.style.display = DisplayStyle.None;
            return;
        }

        slice.style.display = DisplayStyle.Flex;
        slice.style.left = left;
        slice.style.width = width;
        slice.style.backgroundImage = new StyleBackground(texture);
        // Both axes stay 1:1 in the strip's depth. The strip axis is <texture.width> px of authored art
        // (16), not <width>: a 4 px cap stretched across the 16 px texture smears its gold corner into a
        // single washed column, so the narrow slice crops the cap down to its own gold columns.
        slice.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        // The cap draws the authored width and lets overflow crop it; the body must instead cover its
        // whole span, because painting it at the texture's own 16 px left the rest of the rail
        // transparent — the "hole" between the two gold caps. FrameBackMid is column-uniform, so the
        // body's span paints the identical bevel across the gap.
        slice.style.backgroundSize = new BackgroundSize(
            new Length(fillSpan ? width : texture.width),
            new Length(BevelDepth));
        // FrameBackLeft carries the gold in its first columns, FrameBackRight in its last, so each cap
        // anchors to the side that already owns the gold instead of mirroring it.
        slice.style.backgroundPositionX = new BackgroundPosition(
            anchorToFarEnd ? BackgroundPositionKeyword.Right : BackgroundPositionKeyword.Left,
            new Length(0f));
        slice.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(0f));
        slice.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        slice.style.overflow = Overflow.Hidden;
    }

    static void ResetBox(VisualElement element)
    {
        element.style.marginLeft = 0f;
        element.style.marginRight = 0f;
        element.style.marginTop = 0f;
        element.style.marginBottom = 0f;
        element.style.paddingLeft = 0f;
        element.style.paddingRight = 0f;
        element.style.paddingTop = 0f;
        element.style.paddingBottom = 0f;
        element.style.borderLeftWidth = 0f;
        element.style.borderRightWidth = 0f;
        element.style.borderTopWidth = 0f;
        element.style.borderBottomWidth = 0f;
        element.style.borderTopLeftRadius = 0f;
        element.style.borderTopRightRadius = 0f;
        element.style.borderBottomLeftRadius = 0f;
        element.style.borderBottomRightRadius = 0f;
    }
}
