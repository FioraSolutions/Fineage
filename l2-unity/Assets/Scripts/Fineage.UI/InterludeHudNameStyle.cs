using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Retail HUD <c>NameCtrl</c> captions on SmallWnd plates (party rows, pet/summon status, target).
/// interface.xdat leaves <c>fontColor</c> empty; PartyWnd.uc draws <c>PlayerName</c> in Tahoma 9 light grey.
/// Shared default text color in extracted layouts: <c>#FFDCDCDC</c> (e.g. DialogText).
/// Native StatusWnd uses <c>.il-native-hud-name</c> (white + text-shadow); layout-built names match via this helper.
/// </summary>
public static class InterludeHudNameStyle
{
    public const string ClassName = "il-hud-name";

    /// <summary>Retail HUD default on bars and TextBoxes without xdat fontColor (WindowLayouts.json / DialogText).</summary>
    public const string RetailTextColorArgb = "#FFDCDCDC";

    /// <summary>PartyWnd / PetStatusWnd NameCtrl row height in interface.xdat.</summary>
    public const float RetailFontSizePx = 9f;

    public const float RetailTextShadowOffsetXPx = 1f;
    public const float RetailTextShadowOffsetYPx = 1f;
    public const float RetailTextShadowAlpha = 0.95f;

    public static readonly Color RetailTextColor = new Color(220f / 255f, 220f / 255f, 220f / 255f, 1f);

    const string RetailFontResource = "Data/UI/Assets/Font/tahoma";

    public static void Apply(Label label)
    {
        if (label == null)
            return;

        label.AddToClassList(ClassName);
        label.style.color = RetailTextColor;
        label.style.fontSize = RetailFontSizePx;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.unityTextOutlineWidth = 0f;
        label.style.paddingLeft = 0f;
        label.style.paddingRight = 0f;
        label.style.marginLeft = 0f;
        label.style.marginRight = 0f;
        label.style.unityFont = StyleKeyword.None;

        Font font = Resources.Load<Font>(RetailFontResource);
        if (font == null)
        {
            Debug.LogError(
                "[InterludeHudNameStyle] font resource '" + RetailFontResource +
                "' did not load — NameCtrl text may fall back to the panel theme.");
        }
        else
        {
            label.style.unityFontDefinition = new StyleFontDefinition(font);
        }
    }

    public static bool IsRetailLightText(Color color)
    {
        const float epsilon = 0.02f;
        return color.r >= RetailTextColor.r - epsilon
               && color.g >= RetailTextColor.g - epsilon
               && color.b >= RetailTextColor.b - epsilon
               && color.a >= 0.99f;
    }
}