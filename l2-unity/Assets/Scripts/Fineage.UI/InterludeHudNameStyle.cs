using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Retail HUD <c>NameCtrl</c> face (PartyWnd.PlayerName, PetStatusWnd.PetName): Tahoma 9 light grey, one line.
/// <c>interface.xdat</c> leaves <c>fontColor</c> empty; PartyWnd.uc draws names in the client default HUD grey.
/// </summary>
public static class InterludeHudNameStyle
{
    public const string ClassName = "il-hud-name";

    const string RetailFontResource = "Data/UI/Assets/Font/tahoma";

    public static readonly Color RetailTextColor = InterludeHudGaugeBarLabelStyle.RetailTextColor;

    public static void Apply(Label label)
    {
        if (label == null)
            return;

        label.AddToClassList(ClassName);
        label.style.color = RetailTextColor;
        label.style.fontSize = InterludeHudGaugeBarLabelStyle.RetailFontSizePx;
        label.style.unityTextAlign = TextAnchor.MiddleLeft;
        label.style.whiteSpace = WhiteSpace.NoWrap;
        label.style.overflow = Overflow.Hidden;
        label.style.paddingLeft = 0f;
        label.style.paddingRight = 0f;
        label.style.marginLeft = 0f;
        label.style.marginRight = 0f;
        label.style.letterSpacing = 0f;
        label.style.unityTextOutlineWidth = InterludeHudGaugeBarLabelStyle.RetailOutlineWidthPx;
        label.style.unityFont = StyleKeyword.None;

        Font font = Resources.Load<Font>(RetailFontResource);
        if (font == null)
        {
            Debug.LogError(
                "[InterludeHudNameStyle] font resource '" + RetailFontResource +
                "' did not load — HUD name text may fall back to the panel theme.");
        }
        else
        {
            label.style.unityFontDefinition = new StyleFontDefinition(font);
        }
    }

    public static bool IsRetailLightText(Color color) => InterludeHudGaugeBarLabelStyle.IsRetailLightText(color);
}