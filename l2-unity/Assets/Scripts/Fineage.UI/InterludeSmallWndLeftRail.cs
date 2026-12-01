using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude SmallWnd body groups (<c>TargetStatusWnd.BackTex</c> / <c>BackExpTex</c>) are authored at
/// <c>x = 12</c> inside a 176 px window: the xdat stores only the plate, and the 12 px column to its
/// left is the window's vertical frame rail, drawn natively by <c>NCFrameWnd</c> rather than by an xdat
/// control (<c>TargetStatusWnd.uc::OnFrameExpandClick</c> is a native frame callback).
///
/// The rail is the window frame chrome, not a plate end cap. <c>BackTex3</c> is the plate's right end
/// cap and has the gold expand chevron baked into its own pixels (rows 4..14); mirroring it onto the
/// left edge painted a second gold chevron into the gutter. The frame rail is the same blue chrome the
/// title strip uses, so it is painted from <c>FrameBackMid</c> — the authored blue bevel band — laid
/// vertically: the texture's top edge (outer dark line, bright highlight, fade) becomes the window's
/// left edge. Client windows read as a narrow, tall blue rail, matching the Map title chrome.
/// </summary>
public static class InterludeSmallWndLeftRail
{
    public const string ElementName = "SmallWndLeftRail";
    public const string BandName = "SmallWndLeftRailBand";

    /// <summary>Frame chrome blue bevel (FrameBack strip); the same texture the title bar stretches.</summary>
    public const string ChromeTexturePath = "Data/UI/Frame/Interlude/FrameBackMid";

    /// <summary>
    /// FrameBackMid is 16×32 with the blue bevel authored in its top 20 rows; the rest is transparent
    /// padding. The band crops to those rows instead of scaling the pad into the rail.
    /// </summary>
    public const float ChromeOpaqueRows = 20f;

    public const float ChromeTextureHeight = 32f;

    /// <summary>
    /// Paints the vertical frame rail into the gutter left of <paramref name="bodyHost"/>.
    /// <paramref name="inset"/> is the width of that gutter (<c>BackTex.x</c>) and
    /// <paramref name="length"/> the plate height the rail must cover. Returns the rail, or null after
    /// a concrete error naming the missing texture.
    /// </summary>
    public static VisualElement Ensure(
        VisualElement bodyHost,
        float inset,
        float length,
        string context)
    {
        if (bodyHost == null)
        {
            Debug.LogError("[InterludeSmallWndRail] '" + context + "' has no body host for the left rail.");
            return null;
        }

        if (inset <= 0f || length <= 0f)
            return null;

        Texture2D texture = Resources.Load<Texture2D>(ChromeTexturePath);
        if (texture == null)
        {
            Debug.LogError(
                "[InterludeSmallWndRail] '" + context + "' frame chrome texture '" + ChromeTexturePath +
                "' did not load; left rail stays unpainted.");
            return null;
        }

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

        rail.style.position = Position.Absolute;
        rail.style.left = -inset;
        rail.style.top = 0f;
        rail.style.width = inset;
        rail.style.height = length;
        rail.style.marginLeft = 0f;
        rail.style.marginRight = 0f;
        rail.style.marginTop = 0f;
        rail.style.marginBottom = 0f;
        rail.style.paddingLeft = 0f;
        rail.style.paddingRight = 0f;
        rail.style.paddingTop = 0f;
        rail.style.paddingBottom = 0f;
        rail.style.borderLeftWidth = 0f;
        rail.style.borderRightWidth = 0f;
        rail.style.borderTopWidth = 0f;
        rail.style.borderBottomWidth = 0f;
        rail.style.backgroundColor = Color.clear;
        rail.style.backgroundImage = StyleKeyword.None;
        // Crops the band to the gutter: only the outer <inset> px of the rotated strip are visible.
        rail.style.overflow = Overflow.Hidden;

        VisualElement band = rail.Q<VisualElement>(BandName);
        if (band == null)
        {
            band = new VisualElement { name = BandName };
            band.pickingMode = PickingMode.Ignore;
            rail.Add(band);
        }

        // The strip is authored horizontally: <length> wide (stretched across the window) and its 32
        // rows tall, of which the top 20 are the blue bevel. Rotating it -90° lays the top edge on the
        // window's left edge, so the bevel order reads outside-in exactly as the title strip reads
        // top-down. Position it so the rotated band starts at the gutter's left edge.
        band.style.position = Position.Absolute;
        band.style.width = length;
        band.style.height = ChromeOpaqueRows;
        band.style.left = (ChromeOpaqueRows * 0.5f) - (length * 0.5f);
        band.style.top = (length * 0.5f) - (ChromeOpaqueRows * 0.5f);
        band.style.marginLeft = 0f;
        band.style.marginRight = 0f;
        band.style.marginTop = 0f;
        band.style.marginBottom = 0f;
        band.style.paddingLeft = 0f;
        band.style.paddingRight = 0f;
        band.style.paddingTop = 0f;
        band.style.paddingBottom = 0f;
        band.style.borderLeftWidth = 0f;
        band.style.borderRightWidth = 0f;
        band.style.borderTopWidth = 0f;
        band.style.borderBottomWidth = 0f;
        band.style.backgroundColor = Color.clear;
        band.style.backgroundImage = new StyleBackground(texture);
        // Horizontal stretch matches the title strip; rows stay 1:1 so the bevel keeps its authored
        // pixel profile and the transparent pad below row 20 is clipped rather than squeezed in.
        band.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        band.style.backgroundSize = new BackgroundSize(
            Length.Percent(100f),
            new Length(ChromeTextureHeight));
        band.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(0f));
        band.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(0f));
        band.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        band.style.overflow = Overflow.Hidden;
        band.style.rotate = new Rotate(new Angle(-90f, AngleUnit.Degree));

        // The rail lives outside the group's box; the group must not crop it.
        bodyHost.style.overflow = Overflow.Visible;
        return rail;
    }
}
