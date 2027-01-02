using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class CharacterInfoWindow : L2PopupWindow, ICharacterInfoValues
{
    void WireHudCorePacketServices()
    {
        HudCorePacketServices.Bind(characterInfo: this);
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(CharacterInfoWindowCatalog.UxmlResource);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        InitializeNativeChrome();
        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        VisualElement titleBar = _windowEle.Q(InterludeWindowTitleChrome.TitleBarName);
        RegisterClickWindowEvent(_windowEle, titleBar);
    }

    void InitializeNativeChrome()
    {
        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            L10n.Get("ui.window.status"),
            absolutePositioned: false);
        Label titleLabel = titleBar?.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (titleLabel != null)
            L10nUiBinder.SetText(titleLabel, "ui.window.status");
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));
    }
}