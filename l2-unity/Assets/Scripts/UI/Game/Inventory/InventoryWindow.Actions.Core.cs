using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class InventoryWindow : L2PopupWindow
{
    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        InitializeNativeChrome();

        Button trashBtn = (Button)GetElementById("TrashButton");
        if (trashBtn != null)
        {
            trashBtn.AddManipulator(new ButtonClickSoundManipulator(trashBtn));
            trashBtn.AddManipulator(new TooltipManipulator(trashBtn, "Trash"));
            _ = new L2Slot(trashBtn, 100, SlotType.Trash);
        }

        _inventoryCountLabel = GetLabelById("ItemCount");

        _weightTrack = GetElementById("InvenWeight__track");
        _weightFill = GetElementById("InvenWeight__fill");

        _adenaCountLabel = GetLabelById("AdenaText");
        _weightLabel = GetLabelById("InvenWeight__text");
    }

    void InitializeNativeChrome()
    {
        string title = L10n.Get("ui.window.inventory");
        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            title,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);

        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));

        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        RegisterClickWindowEvent(_windowEle, titleBar);
    }
}