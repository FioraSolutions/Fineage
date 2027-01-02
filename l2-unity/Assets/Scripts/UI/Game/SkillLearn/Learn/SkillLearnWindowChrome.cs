using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Title chrome for <see cref="SkillLearnWindow"/> (acquire-skill list popup).</summary>
public static class SkillLearnWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = SkillLearnWindowCatalog.DefaultTitle)
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(SkillLearnWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(SkillLearnWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[SkillLearnWindow] missing UI texture resource=\""
                + SkillLearnWindowCatalog.InteriorBackResource
                + "\" (SkillLearnWnd interior panels).");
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