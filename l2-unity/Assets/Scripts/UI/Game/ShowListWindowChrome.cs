using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="ShowListWindow"/> and other consumers of its UXML.</summary>
public static class ShowListWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = ShowListWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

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