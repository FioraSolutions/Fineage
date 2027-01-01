using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="ExitWindow"/> (Play Report popup).</summary>
public static class ExitWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = ExitWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(ExitWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(ExitWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[ExitWindow] missing UI texture resource=\""
                + ExitWindowCatalog.InteriorBackResource
                + "\" (ExitWnd interior panels).");
        }

        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            windowEle,
            titleText,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(windowEle);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, windowEle));

        owner.RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        owner.RegisterCloseWindowEvent("cancel-button");
        owner.RegisterClickWindowEvent(windowEle, titleBar);
    }
}