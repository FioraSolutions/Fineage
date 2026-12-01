using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude SmallWnd body groups (<c>TargetStatusWnd.BackTex</c> / <c>BackExpTex</c>) are authored at
/// <c>x = 12</c> inside a 176 px window: the xdat stores only the plate, and the 12 px column to its
/// left is the window's vertical frame rail, drawn by the native <c>NCFrameWnd</c>
/// (<c>TargetStatusWnd.uc::OnFrameExpandClick</c> is a native frame callback, not an xdat control).
/// The rail is the plate's own <c>BackTex3</c> end cap mirrored onto the left edge, so the window keeps
/// a solid left border painted from the imported Interlude texture instead of a stand-in sprite.
/// </summary>
public static class InterludeSmallWndLeftRail
{
    public const string ElementName = "SmallWndLeftRail";

    /// <summary>
    /// Adds the mirrored end cap to <paramref name="bodyHost"/>.
    /// <paramref name="inset"/> is the distance from the window's left border to the body group
    /// (<c>BackTex.x</c>), <paramref name="capWidth"/> the authored cap region width and
    /// <paramref name="capHeight"/> its height. Returns the rail, or null after a concrete error
    /// naming the missing texture.
    /// </summary>
    public static VisualElement Ensure(
        VisualElement bodyHost,
        float inset,
        float capWidth,
        float capHeight,
        string capResourcePath,
        string context)
    {
        if (bodyHost == null)
        {
            Debug.LogError("[InterludeSmallWndRail] '" + context + "' has no body host for the left rail.");
            return null;
        }

        if (inset <= 0f || capWidth <= 0f || capHeight <= 0f)
            return null;

        if (string.IsNullOrEmpty(capResourcePath))
        {
            Debug.LogError(
                "[InterludeSmallWndRail] '" + context + "' has a " + inset +
                " px left inset but no Back3 end cap texture to mirror onto it.");
            return null;
        }

        Texture2D texture = Resources.Load<Texture2D>(capResourcePath);
        if (texture == null)
        {
            Debug.LogError(
                "[InterludeSmallWndRail] '" + context + "' end cap texture '" + capResourcePath +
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
        rail.style.height = capHeight;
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
        rail.style.backgroundImage = new StyleBackground(texture);

        // The cap is authored for the plate's RIGHT end: [plate fill][edge][bevel][transparent pad].
        // Mirrored onto the left edge, its bevel becomes the window's outer border. The authored region
        // already starts at the texture's left edge (uv 0,0), so anchoring at 0 is exact — a texture
        // read here would need Read/Write, which UI atlases do not enable.
        rail.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
        rail.style.backgroundSize = new BackgroundSize(new Length(capWidth), new Length(capHeight));
        rail.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, new Length(0f));
        rail.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, new Length(0f));
        rail.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        rail.style.overflow = Overflow.Hidden;
        rail.style.scale = new Scale(new Vector2(-1f, 1f));

        // The rail lives outside the group's box; the group must not crop it.
        bodyHost.style.overflow = Overflow.Visible;
        return rail;
    }
}