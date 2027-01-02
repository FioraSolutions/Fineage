using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Shared title chrome for <see cref="RecipeBookWindow"/> and <see cref="RecipeShopBrowseWindow"/>.</summary>
public static class RecipeBookWindowChrome
{
    public static void Apply(L2PopupWindow owner, VisualElement windowEle, string titleText = "Recipe book")
    {
        if (owner == null || windowEle == null)
            return;

        if (!string.IsNullOrEmpty(RecipeBookWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(RecipeBookWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[RecipeBookWindow] missing UI texture resource=\""
                + RecipeBookWindowCatalog.InteriorBackResource
                + "\" (RecipeBookWnd interior back).");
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