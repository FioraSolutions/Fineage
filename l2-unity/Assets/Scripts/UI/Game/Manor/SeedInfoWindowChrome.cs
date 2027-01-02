using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="SeedInfoWindow"/> (manor seed / crop / basic-info tabs).</summary>
public static class SeedInfoWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = SeedInfoWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(SeedInfoWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(SeedInfoWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[SeedInfoWindow] missing UI texture resource=\""
                + SeedInfoWindowCatalog.InteriorBackResource
                + "\" (SeedInfoWnd interior).");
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