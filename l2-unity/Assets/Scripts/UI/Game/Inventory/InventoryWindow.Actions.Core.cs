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
        BindCrystallizeChrome();

        Button crystallizeBtn = (Button)GetElementById("CrystallizeButton");
        TooltipManipulator crystallizeTooltip = null;
        if (crystallizeBtn != null)
        {
            crystallizeBtn.AddManipulator(new ButtonClickSoundManipulator(crystallizeBtn));
            crystallizeTooltip = new TooltipManipulator(crystallizeBtn, string.Empty);
            crystallizeBtn.AddManipulator(crystallizeTooltip);
            _ = new L2Slot(crystallizeBtn, 101, SlotType.Crystallize);
        }

        Button trashBtn = (Button)GetElementById("TrashButton");
        TooltipManipulator trashTooltip = null;
        if (trashBtn != null)
        {
            trashBtn.AddManipulator(new ButtonClickSoundManipulator(trashBtn));
            trashTooltip = new TooltipManipulator(trashBtn, string.Empty);
            trashBtn.AddManipulator(trashTooltip);
            _ = new L2Slot(trashBtn, 100, SlotType.Trash);
        }

        RegisterInventoryChromeTooltips(crystallizeTooltip, trashTooltip);

        _inventoryCountLabel = GetLabelById("ItemCount");

        _weightTrack = GetElementById("InvenWeight__track");
        _weightFill = GetElementById("InvenWeight__fill");

        _adenaCountLabel = GetLabelById("AdenaText");
        _weightLabel = GetLabelById("InvenWeight__text");
    }

    void InitializeNativeChrome()
    {
        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            string.Empty,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);

        if (titleBar != null)
        {
            Label titleLabel = titleBar.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
            if (titleLabel != null)
                L10nUiBinder.SetText(titleLabel, "ui.window.inventory");
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));
        }

        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        RegisterClickWindowEvent(_windowEle, titleBar);
    }
}