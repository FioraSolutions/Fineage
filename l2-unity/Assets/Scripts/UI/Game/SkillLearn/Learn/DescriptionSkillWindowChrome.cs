using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="DescriptionSkillWindow"/> (skill learn description popup).</summary>
public static class DescriptionSkillWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = DescriptionSkillWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(DescriptionSkillWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(DescriptionSkillWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[DescriptionSkillWindow] missing UI texture resource=\""
                + DescriptionSkillWindowCatalog.InteriorBackResource
                + "\" (DescriptionSkillWnd interior panels).");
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