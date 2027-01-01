using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Single unified Interlude vertical scrollbar helper (L2UI_CH3 dark-blue thumb + square up/down
/// arrows) shared across all scrollable windows (ChatWnd, SystemMsgWnd, InventoryWnd, etc.) (#2461, #2268).
/// </summary>
public static class L2InterludeScrollView
{
    public const string BaseClass = "l2-scroll-view";
    public const string LeftColumnClass = "l2-scroll-view--left-column";
    public const string RightColumnClass = "l2-scroll-view--right-column";

    /// <summary>Matches <c>.l2-scroll-view .unity-scroller</c> width in L2StyleSheet.uss.</summary>
    public const float ScrollerWidthPx = 14f;

    /// <summary>Left margin on the vertical scroller in L2StyleSheet.uss.</summary>
    public const float ScrollerMarginLeftPx = 4f;

    /// <summary>Gap between scroller column and text in L2StyleSheet.uss.</summary>
    public const float ScrollerMarginRightPx = 4f;

    /// <summary>Horizontal space reserved for the left scrollbar column (scroller + margins).</summary>
    public const float ScrollColumnWidthPx =
        ScrollerWidthPx + ScrollerMarginLeftPx + ScrollerMarginRightPx;

    /// <summary>Left text inset on chat and system-message lines so text clears the 2px frame border even when the Auto scroller is hidden (#2268).</summary>
    public const float TextLeftPaddingPx = 4f;

    /// <summary>ChatWnd.uc SetScrollBarPosition host x inset; applied via <c>.il-native-chat-scroll</c> padding-left (#2930).</summary>
    public const float ChatHostScrollColumnInsetPx = 5f;

    /// <summary>
    /// Inset from the chat host left edge to the vertical scroller. ChatWnd tab areas and SystemMsgWnd must
    /// use the same host padding-left (0) so both scrollbars share one vertical line (#2545).
    /// </summary>
    public static float ChatScrollColumnInsetFromHostPx => ChatHostScrollColumnInsetPx;

    public const string ScrollBarUpResource = "Data/UI/Assets/Scrollbar/ScrollBarUpBtn";
    public const string ScrollBarUpOverResource = "Data/UI/Assets/Scrollbar/scrollbarupbtn_over";
    public const string ScrollBarUpOnResource = "Data/UI/Assets/Scrollbar/ScrollBarUpOnBtn";
    public const string ScrollBarDownResource = "Data/UI/Assets/Scrollbar/ScrollBarDownBtn";
    public const string ScrollBarDownOverResource = "Data/UI/Assets/Scrollbar/scrollbardownbtn_over";
    public const string ScrollBarDownOnResource = "Data/UI/Assets/Scrollbar/ScrollBarDownOnBtn";
    public const string ScrollBarThumbResource = "Data/UI/Assets/Scrollbar/SliderBar";
    public const string ScrollBarTrackResource = "Data/UI/Assets/Scrollbar/ScrollBarBack";

    /// <summary>
    /// Places the unified Interlude vertical scrollbar on the LEFT edge (ChatWnd, SystemMsgWnd).
    /// In UITK ScrollView, <c>contentAndVerticalScrollContainer</c> holds [viewport, verticalScroller],
    /// so <c>RowReverse</c> places the vertical scrollbar on the left and content on the right.
    /// </summary>
    public static void ApplyLeftColumn(ScrollView scrollView)
    {
        ApplyLeftColumn(scrollView, alwaysVisible: false);
    }

    /// <summary>
    /// Left scrollbar column. <paramref name="alwaysVisible"/> keeps the scrollbar drawn even when the list
    /// does not overflow (Interlude ChatWnd / SystemMsgWnd always show it); other windows keep Auto.
    /// </summary>
    public static void ApplyLeftColumn(ScrollView scrollView, bool alwaysVisible)
    {
        if (scrollView == null)
        {
            Debug.LogError("[L2InterludeScrollView] ApplyLeftColumn called with null ScrollView.");
            return;
        }

        ApplyCommon(scrollView, alwaysVisible ? ScrollerVisibility.AlwaysVisible : ScrollerVisibility.Auto);
        scrollView.RemoveFromClassList(RightColumnClass);
        scrollView.AddToClassList(LeftColumnClass);
        SetContainerDirection(scrollView, FlexDirection.RowReverse);

        VisualElement viewport = scrollView.contentViewport;
        if (viewport != null)
        {
            viewport.style.marginLeft = 0f;
            viewport.style.marginRight = 0f;
            viewport.style.paddingLeft = 0f;
        }

        VisualElement content = scrollView.contentContainer;
        if (content != null)
        {
            content.style.minWidth = 0f;
            content.style.overflow = Overflow.Hidden;
        }
    }

    /// <summary>
    /// Places the unified Interlude vertical scrollbar on the RIGHT edge (InventoryWnd, Skills, etc.).
    /// </summary>
    public static void ApplyRightColumn(ScrollView scrollView)
    {
        if (scrollView == null)
        {
            Debug.LogError("[L2InterludeScrollView] ApplyRightColumn called with null ScrollView.");
            return;
        }

        ApplyCommon(scrollView, ScrollerVisibility.AlwaysVisible);
        scrollView.RemoveFromClassList(LeftColumnClass);
        scrollView.AddToClassList(RightColumnClass);
        SetContainerDirection(scrollView, FlexDirection.Row);
    }

    static void ApplyCommon(ScrollView scrollView, ScrollerVisibility verticalScrollerVisibility)
    {
        scrollView.AddToClassList(BaseClass);
        scrollView.verticalScrollerVisibility = verticalScrollerVisibility;
        scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

        if (scrollView.verticalScroller == null)
            Debug.LogError($"[L2InterludeScrollView] verticalScroller is missing on ScrollView '{scrollView.name}'.");

        VisualElement viewport = scrollView.contentViewport;
        if (viewport == null)
            Debug.LogError($"[L2InterludeScrollView] contentViewport is missing on ScrollView '{scrollView.name}'.");
        else
            viewport.style.overflow = Overflow.Hidden;
    }

    static void SetContainerDirection(ScrollView scrollView, FlexDirection direction)
    {
        VisualElement container = scrollView.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
        if (container == null)
        {
            Debug.LogError($"[L2InterludeScrollView] unity-scroll-view__content-and-vertical-scroll-container is missing on ScrollView '{scrollView.name}'.");
            return;
        }
        container.style.flexDirection = direction;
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
        ok &= ValidateTexture(ScrollBarUpOverResource, logPrefix);
        ok &= ValidateTexture(ScrollBarUpOnResource, logPrefix);
        ok &= ValidateTexture(ScrollBarDownResource, logPrefix);
        ok &= ValidateTexture(ScrollBarDownOverResource, logPrefix);
        ok &= ValidateTexture(ScrollBarDownOnResource, logPrefix);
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
