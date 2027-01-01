using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="MultiSellWindow"/> (multi-sell exchange popup).</summary>
public static class MultiSellWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = MultiSellWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(MultiSellWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(MultiSellWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[MultiSellWindow] missing UI texture resource=\""
                + MultiSellWindowCatalog.InteriorBackResource
                + "\" (MultiSellWnd interior panels).");
        }

        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            windowEle,
            titleText,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(windowEle);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, windowEle));

        owner.RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        owner.RegisterClickWindowEvent(windowEle, titleBar);
    }
}