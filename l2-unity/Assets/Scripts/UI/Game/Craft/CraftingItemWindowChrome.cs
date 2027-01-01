using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="CraftingItemWindow"/> (Create item popup).</summary>
public static class CraftingItemWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = CraftingItemWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(CraftingItemWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(CraftingItemWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[CraftingItemWindow] missing UI texture resource=\""
                + CraftingItemWindowCatalog.InteriorBackResource
                + "\" (CraftingItemWnd interior panels).");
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