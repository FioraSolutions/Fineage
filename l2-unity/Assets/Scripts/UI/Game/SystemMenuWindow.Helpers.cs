using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SystemMenuWindow : L2PopupWindow
{
    readonly OptionsPanelOpenState _optionsState = new OptionsPanelOpenState();

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        _root = root;

        yield return new WaitForEndOfFrame();

        InitializeNativeChromeAndRows();
        HideWindow();
    }

    internal void InitializeNativeChromeAndRows()
    {
        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            L10n.Get(SystemMenuCatalog.WindowTitleKey),
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);

        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));

        ApplyCatalogPresentation();
        WireCatalogRows();
        L10n.LocaleChanged += ApplyCatalogPresentation;
        _windowEle.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            L10n.LocaleChanged -= ApplyCatalogPresentation;
        });
        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);

        Button minimizeButton = _windowEle.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
        RegisterMinimizeToIcon(
            minimizeButton,
            SystemMenuCatalog.MinimizedIconPath,
            L10n.Get(SystemMenuCatalog.MinimizedTooltipKey),
            "SystemMenuWindowMinimized");

        RegisterClickWindowEvent(_windowEle, titleBar);
    }

    void ApplyCatalogPresentation()
    {
        foreach (SystemMenuCatalog.Entry entry in SystemMenuCatalog.Entries)
        {
            Button row = _windowEle.Q<Button>(entry.RowName);
            if (row == null)
            {
                Debug.LogError("[SystemMenu] Missing row UI element " + entry.RowName + " in SystemMenuWindow.uxml");
                continue;
            }

            Label label = row.Q<Label>("text");
            if (label != null)
                L10nUiBinder.SetText(label, entry.LabelKey);
        }
    }

    void WireCatalogRows()
    {
        foreach (SystemMenuCatalog.Entry entry in SystemMenuCatalog.Entries)
        {
            Button row = _windowEle.Q<Button>(entry.RowName);
            if (row == null)
                continue;

            row.AddManipulator(new ButtonClickSoundManipulator(row));
            SystemMenuItemId captured = entry.Id;
            row.RegisterCallback<ClickEvent>(_ => OnMenuRowClicked(captured));
        }
    }

    internal void InvokeRowClickForTest(SystemMenuItemId item) => OnMenuRowClicked(item);

    void OnMenuRowClicked(SystemMenuItemId item)
    {
        HideWindow();
        if (item == SystemMenuItemId.Options)
        {
            HandleOptionsButtonClick();
            return;
        }

        SystemMenuCommands.Execute(item);
    }

    void HandleOptionsButtonClick()
    {
        VisualElement host = _root.panel != null ? _root.panel.visualTree : _root;
        OptionWndToggle.Toggle(host, ref _options, _optionsState);
    }

    public override void ShowWindow()
    {
        base.ShowWindow();
        SystemUIPacketServices.Ui?.WindowOpened(this);
    }

    public override void HideWindow()
    {
        base.HideWindow();
        SystemUIPacketServices.Ui?.WindowClosed(this);
    }
}
