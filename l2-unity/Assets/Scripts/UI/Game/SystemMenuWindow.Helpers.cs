using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class SystemMenuWindow : L2PopupWindow
{
    readonly OptionsPanelOpenState _optionsState = new OptionsPanelOpenState();

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        _root = root;

        yield return new WaitForEndOfFrame();

        ApplyCatalogPresentation();
        WireCatalogRows();
        RegisterCloseWindowEventByName("CloseButton");

        _windowHeight = _windowEle.worldBound.height;
        RegisterClickWindowEvent(_windowEle, null);

        HideWindow();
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

            VisualElement icon = row.Q<VisualElement>("icon");
            if (icon != null)
            {
                Texture2D tex = L2UiResources.LoadTexture(entry.IconResourcePath);
                if (tex != null)
                    icon.style.backgroundImage = new StyleBackground(tex);
            }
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

    public override void ToggleHideWindow()
    {
        Vector2 basePosition = HudCorePacketServices.Menu.GetWindowPosition();
        _windowEle.transform.position = new Vector2(basePosition.x, basePosition.y - _windowHeight);
        base.ToggleHideWindow();
    }

    public override void ShowWindow()
    {
        base.ShowWindow();
        SystemUIPacketServices.Ui.WindowOpened(this);
    }

    public override void HideWindow()
    {
        base.HideWindow();
        SystemUIPacketServices.Ui.WindowClosed(this);
    }
}