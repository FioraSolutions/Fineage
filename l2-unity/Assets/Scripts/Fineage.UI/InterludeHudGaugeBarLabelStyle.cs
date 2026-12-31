using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shared overlay text for xdat gauge controls (<see cref="InterludeWindowLayout"/> StatusBar / BarCtrl / Progress).
/// Interlude does not store fontColor on those controls in interface.xdat; the client draws the retail HUD
/// face in one place (light text + dark outline/shadow). StatusWnd CP/HP/MP/EXP, target/party/pet bars all
/// use the same path. UITK text outline at 9px blobs on Unity 6000.x; halo comes from USS <c>text-shadow</c> (#3183).
/// </summary>
public static class InterludeHudGaugeBarLabelStyle
{
    /// <summary>USS class applied to every layout-built gauge overlay label.</summary>
    public const string ClassName = "il-hud-gauge-bar-label";

    const string RetailFontResource = "Data/UI/Assets/Font/tahoma";

    /// <summary>
    /// Retail HUD default text on bars and most TextBox controls without an explicit fontColor in xdat
    /// (#FFDCDCDC in WindowLayouts.json, e.g. DialogText).
    /// </summary>
    public const string RetailTextColorArgb = "#FFDCDCDC";

    /// <summary>Matches <c>DetailStatusWnd</c> / StatusWnd bar height constant (12 px).</summary>
    public const float RetailFontSizePx = 9f;

    /// <summary>No UITK outline on 9px HUD captions; readability uses USS text-shadow (same as native StatusWnd).</summary>
    public const float RetailOutlineWidthPx = 0f;

    public const float RetailTextShadowOffsetXPx = 1f;
    public const float RetailTextShadowOffsetYPx = 1f;
    public const float RetailTextShadowBlurRadiusPx = 0f;
    public const float RetailTextShadowAlpha = 0.95f;

    public static readonly Color RetailTextColor = new Color(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    public static readonly Color RetailTextShadowColor = new Color(0f, 0f, 0f, RetailTextShadowAlpha);

    /// <summary>
    /// Paints the shared retail gauge label look. Call from the layout pass only; do not duplicate per window.
    /// </summary>
    public static void Apply(Label label)
    {
        if (label == null)
            return;

        label.AddToClassList(ClassName);
        label.style.color = RetailTextColor;
        label.style.fontSize = RetailFontSizePx;
        label.style.unityTextAlign = TextAnchor.MiddleCenter;
        label.style.unityTextOutlineWidth = RetailOutlineWidthPx;
        ApplyRetailTextShadow(label);
        label.style.letterSpacing = 0f;
        label.style.paddingLeft = 0f;
        label.style.unityFont = StyleKeyword.None;
        Font font = Resources.Load<Font>(RetailFontResource);
        if (font == null)
        {
            Debug.LogError(
                "[InterludeHudGaugeBarLabelStyle] font resource '" + RetailFontResource +
                "' did not load — gauge bar text may fall back to the panel theme.");
        }
        else
        {
            label.style.unityFontDefinition = new StyleFontDefinition(font);
        }
    }

    /// <summary>Interlude HUD gauge/name captions: USS text-shadow plus inline so Unity 600 resolves the halo.</summary>
    public static void ApplyRetailTextShadow(Label label)
    {
        if (label == null)
            return;

        label.style.textShadow = new TextShadow
        {
            offset = new Vector2(RetailTextShadowOffsetXPx, RetailTextShadowOffsetYPx),
            blurRadius = RetailTextShadowBlurRadiusPx,
            color = RetailTextShadowColor
        };
    }

    /// <summary>Native StatusWnd gauge captions and player name (USS classes set layout; inline shadow matches retail halo).</summary>
    public static void WireNativeStatusWndCaptionShadows(VisualElement statusWndRoot)
    {
        if (statusWndRoot == null)
            return;

        statusWndRoot.Query<Label>(className: "il-native-gauge-text").ForEach(ApplyRetailTextShadow);
        Label userName = statusWndRoot.Q<Label>("UserName");
        if (userName != null)
            ApplyRetailTextShadow(userName);
    }

    /// <summary>
    /// Edit-mode / unit regression helper: true when inline color is the retail HUD light (not UITK theme black).
    /// </summary>
    public static bool IsRetailLightText(Color color)
    {
        const float epsilon = 0.02f;
        return color.r >= RetailTextColor.r - epsilon
               && color.g >= RetailTextColor.g - epsilon
               && color.b >= RetailTextColor.b - epsilon
               && color.a >= 0.99f;
    }
}