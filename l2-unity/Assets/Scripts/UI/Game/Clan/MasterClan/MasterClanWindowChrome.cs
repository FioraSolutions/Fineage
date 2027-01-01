using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for the master clan panel inside <see cref="ClanWindow"/>.</summary>
public static class MasterClanWindowChrome
{
    public static void Apply(
        L2PopupWindow owner,
        VisualElement chromeHost,
        VisualElement dragTarget,
        string titleText = MasterClanWindowCatalog.DefaultTitle)
    {
        if (owner == null || chromeHost == null || dragTarget == null)
            return;

        if (!string.IsNullOrEmpty(MasterClanWindowCatalog.PanelBackResource)
            && Resources.Load<Texture2D>(MasterClanWindowCatalog.PanelBackResource) == null)
        {
            Debug.LogError(
                "[MasterClanWindow] missing UI texture resource=\""
                + MasterClanWindowCatalog.PanelBackResource
                + "\" (panel backgrounds).");
        }

        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            chromeHost,
            titleText,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(chromeHost);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, dragTarget));

        owner.RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        owner.RegisterClickWindowEvent(dragTarget, titleBar);
    }
}