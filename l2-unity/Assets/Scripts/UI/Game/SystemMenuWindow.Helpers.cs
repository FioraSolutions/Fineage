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
            SystemMenuCatalog.WindowTitle,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);

        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));

        ApplyCatalogPresentation();
        WireCatalogRows();
        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);

        Button minimizeButton = _windowEle.Q<Button>(InterludeWindowTitleChrome.MinimizeButtonName);
        RegisterMinimizeToIcon(
            minimizeButton,
            SystemMenuCatalog.MinimizedIconPath,
            SystemMenuCatalog.MinimizedTooltip,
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
                label.text = entry.Label;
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
        OptionsPanelToggle.Toggle(host, ref _options, _optionsState);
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
