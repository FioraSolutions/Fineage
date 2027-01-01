using UnityEngine;
using UnityEngine.UIElements;

public partial class ActionWindow : L2PopupWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        InitializeNativeChrome();
        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        VisualElement titleBar = _windowEle.Q(InterludeWindowTitleChrome.TitleBarName);
        RegisterClickWindowEvent(_windowEle, titleBar);

        _basicContainer = GetElementById("BasicSlots");
        _partyContainer = GetElementById("PartySlots");
        _socialContainer = GetElementById("SocialSlots");
    }

    void InitializeNativeChrome()
    {
        if (_windowEle == null)
            return;

        if (!string.IsNullOrEmpty(ActionWindowCatalog.InteriorBackResource)
            && Resources.Load<Texture2D>(ActionWindowCatalog.InteriorBackResource) == null)
        {
            Debug.LogError(
                "[ActionWindow] missing UI texture resource=\""
                + ActionWindowCatalog.InteriorBackResource
                + "\" (ActionWnd interior back).");
        }

        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            "Actions",
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));
    }
}