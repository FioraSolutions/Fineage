using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude HUD list scroll: native L2 vertical column (up / track / down) on the left,
/// text viewport to the right. Shared by ChatWnd tabs and SystemMsgWnd.
/// </summary>
public static class L2InterludeScrollView
{
    public const string LeftColumnClass = "l2-scroll-view--left-column";

    /// <summary>Matches <c>.l2-scroll-view .unity-scroller</c> width in L2StyleSheet.uss.</summary>
    public const float ScrollerWidthPx = 14f;

    /// <summary>Left margin on the vertical scroller in L2StyleSheet.uss.</summary>
    public const float ScrollerMarginLeftPx = 4f;

    /// <summary>Gap between scroller column and text in L2StyleSheet.uss.</summary>
    public const float ScrollerMarginRightPx = 4f;

    /// <summary>Horizontal space reserved for the left scrollbar column (scroller + margins).</summary>
    public const float ScrollColumnWidthPx =
        ScrollerWidthPx + ScrollerMarginLeftPx + ScrollerMarginRightPx;

    public const string ScrollBarUpResource = "Data/UI/Assets/Scrollbar/ScrollBarUpBtn";
    public const string ScrollBarDownResource = "Data/UI/Assets/Scrollbar/ScrollBarDownBtn";
    public const string ScrollBarThumbResource = "Data/UI/Assets/Scrollbar/SliderBar";
    public const string ScrollBarTrackResource = "Data/UI/Assets/Scrollbar/ScrollBarBack";

    public static void ApplyLeftColumn(ScrollView scrollView)
    {
        if (scrollView == null)
            return;

        scrollView.AddToClassList("l2-scroll-view");
        scrollView.AddToClassList(LeftColumnClass);
        scrollView.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

        VisualElement viewport = scrollView.contentViewport;
        if (viewport != null)
        {
            viewport.style.overflow = Overflow.Hidden;
            viewport.style.marginLeft = 0f;
            viewport.style.marginRight = 0f;
            viewport.style.paddingLeft = 0f;
        }
    }

    public static bool TryGetVerticalScroller(ScrollView scrollView, out Scroller scroller)
    {
        scroller = scrollView != null ? scrollView.verticalScroller : null;
        return scroller != null;
    }

    public static bool ValidateInterludeTextures(string logPrefix)
    {
        bool ok = true;
        ok &= ValidateTexture(ScrollBarUpResource, logPrefix);
        ok &= ValidateTexture(ScrollBarDownResource, logPrefix);
        ok &= ValidateTexture(ScrollBarThumbResource, logPrefix);
        ok &= ValidateTexture(ScrollBarTrackResource, logPrefix);
        return ok;
    }

    static bool ValidateTexture(string resourcePath, string logPrefix)
    {
        if (Resources.Load<Texture2D>(resourcePath) != null)
            return true;
        Debug.LogError($"[{logPrefix}] missing Interlude scroll texture path='{resourcePath}'.");
        return false;
    }
}