using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shared overlay text for xdat gauge controls (<see cref="InterludeWindowLayout"/> StatusBar / BarCtrl / Progress).
/// Interlude does not store fontColor on those controls in interface.xdat; the client draws the retail HUD
/// face in one place (light text + dark outline/shadow). StatusWnd CP/HP/MP/EXP, target/party/pet bars all
/// use the same path.
/// </summary>
public static class InterludeHudGaugeBarLabelStyle
{
    /// <summary>USS class applied to every layout-built gauge overlay label.</summary>
    public const string ClassName = "il-hud-gauge-bar-label";

    /// <summary>
    /// Retail HUD default text on bars and most TextBox controls without an explicit fontColor in xdat
    /// (#FFDCDCDC in WindowLayouts.json, e.g. DialogText).
    /// </summary>
    public const string RetailTextColorArgb = "#FFDCDCDC";

    /// <summary>Matches <c>DetailStatusWnd</c> / StatusWnd bar height constant (12 px).</summary>
    public const float RetailFontSizePx = 9f;

    public const float RetailOutlineWidthPx = 1f;

    public static readonly Color RetailTextColor = ParseRetailColor();
    public static readonly Color RetailOutlineColor = Color.black;

    static Color ParseRetailColor()
    {
        if (ColorUtility.TryParseHtmlString(RetailTextColorArgb, out Color color))
            return color;
        Debug.LogError(
            "[InterludeHudGaugeBarLabel] RetailTextColorArgb '" + RetailTextColorArgb + "' is not a hex color.");
        return new Color(220f / 255f, 220f / 255f, 220f / 255f, 1f);
    }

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
        label.style.unityTextOutlineColor = RetailOutlineColor;
        label.style.letterSpacing = 0f;
        label.style.paddingLeft = 0f;
        label.style.unityFont = StyleKeyword.Null;
        label.style.unityFontDefinition = StyleKeyword.Null;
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