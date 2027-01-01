using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="SellCropListWindow"/> (manor crop sell list).</summary>
public static class SellCropListWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = SellCropListWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(SellCropListWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(SellCropListWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[SellCropListWindow] missing UI texture resource=\""
                + SellCropListWindowCatalog.InteriorBackResource
                + "\" (SellCropListWnd interior).");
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