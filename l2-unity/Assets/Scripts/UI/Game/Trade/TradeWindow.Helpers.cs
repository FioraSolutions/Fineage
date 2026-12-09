using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeWindow : L2PopupWindow
{
    protected override void LoadAssets()
    {
        // The whole TradeWnd — plate, labels, three ItemWindows, weight counter, three buttons — is authored
        // in interface.xdat. The UXML is an empty host, like PartyWnd / PetStatusWnd.
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/TradeWindow");
    }

    protected override System.Collections.IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        // Placement comes from the extracted wndDefPos through InterludeWindowLayout.Apply (TradeWnd is
        // CENTER); a second generic centring pass would re-place the window behind the layout's back.
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (!InterludeWindowLayout.Apply(_windowEle, LayoutName))
        {
            throw new InterludeDataMissingException(
                "window layout", LayoutName, "Resources/Data/UI/Interlude/WindowLayouts.json",
                "The exchange window has no retail plate, lists or buttons.");
        }

        var dragArea = GetElementByClass("drag-area");
        if (dragArea != null)
            dragArea.AddManipulator(new DragManipulator(dragArea, _windowEle));
        RegisterClickWindowEvent(_windowEle, dragArea);

        _targetNameLabel = GetLabelById("TargetName");
        _invenWeightBox = GetElementById("InvenWeight");
        _okButton = GetElementById("OKButton") as Button;
        _cancelButton = GetElementById("CancelButton") as Button;
        _moveButton = GetElementById("MoveButton") as Button;

        _inventoryList = GetElementById(InventoryListName);
        _myList = GetElementById(MyListName);
        _otherList = GetElementById(OtherListName);

        if (_inventoryList == null || _myList == null || _otherList == null)
        {
            throw new InterludeDataMissingException(
                "control", "InventoryList/MyList/OtherList", "TradeWnd layout",
                "ItemWindows are missing after the layout pass (InventoryList="
                + (_inventoryList != null) + ", MyList=" + (_myList != null) + ", OtherList="
                + (_otherList != null) + ").");
        }

        BindList(_inventoryList, InventoryListName, _inventorySlots);
        BindList(_myList, MyListName, _ownOfferSlots);
        BindList(_otherList, OtherListName, _partnerOfferSlots);

        if (_targetNameLabel == null)
        {
            throw new InterludeDataMissingException(
                "control", "TargetName", "TradeWnd layout",
                "The exchange header would never show the partner name.");
        }

        if (_invenWeightBox == null)
        {
            throw new InterludeDataMissingException(
                "control", "InvenWeight", "TradeWnd layout",
                "The load counter would never be painted.");
        }

        BuildWeightText();
        WireButton(_okButton, "OKButton", OnOkClicked);
        WireButton(_cancelButton, "CancelButton", OnCancelClicked);
        WireButton(_moveButton, "MoveButton", OnMoveClicked);
        ApplyButtonLabels();
    }

    /// <summary>
    /// Turns the cells <see cref="InterludeItemGrid"/> stamped into the list into live slots. The last
    /// <c>row * col</c> cells are the visible store; the retail list keeps a selection index, so every cell
    /// reports the index it was stamped with.
    /// </summary>
    private void BindList(VisualElement host, string listName, List<TradeListSlot> slots)
    {
        slots.Clear();
        int count = 0;
        for (int i = 0; ; i++)
        {
            VisualElement cell = host.Q<VisualElement>(InterludeItemGrid.CellName(i));
            if (cell == null)
                break;

            slots.Add(new TradeListSlot(i, cell, listName, OnSlotSelected, OnListDoubleClick));
            cell.userData = slots[i];
            count++;
        }

        if (count == 0)
        {
            throw new InterludeDataMissingException(
                "control", listName, "TradeWnd layout",
                "The ItemWindow has no cells to bind, so items cannot be listed.");
        }
    }

    /// <summary>
    /// <c>UIAPI_ITEMWINDOW.GetSelectedNum("TradeWnd.InventoryList")</c>: pressing a cell selects it. The
    /// selection is a list index, not an object id, because the original clears it when a row disappears.
    /// </summary>
    private void OnSlotSelected(TradeListSlot slot)
    {
        if (slot == null || slot.ListName != InventoryListName)
            return;

        _selectedInventoryIndex = slot.Position;
    }

    private static void WireButton(Button button, string controlName, Action onClick)
    {
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", controlName, "TradeWnd layout",
                "The button is missing after the layout pass, so its action can never fire.");
        }

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.clicked += onClick;
    }

    /// <summary>
    /// Interlude button faces carry no text: <c>DialogBox.uc OnLoad</c> calls
    /// <c>SetButtonName(1337, 1342)</c> and NCCalculate paints the sysstring over the <c>btn1_normal</c>
    /// face. The same two strings label this window's OK / Cancel. See <see cref="InterludeButtonLabel"/>.
    /// </summary>
    private void ApplyButtonLabels()
    {
        InterludeButtonLabel.Apply(_okButton, InterludeButtonLabel.SysStringOk, "Trade");
        InterludeButtonLabel.Apply(_cancelButton, InterludeButtonLabel.SysStringCancel, "Trade");
    }

    /// <summary>
    /// <c>NCInvenWeightWnd</c> paints the load percentage inside its own 70×12 box. The xdat authors the
    /// control with no text child, so the label is created here. <c>TradeWnd.uc Clear</c> resets it with
    /// <c>UIAPI_INVENWEIGHT.ZeroWeight</c>; the lists move it with AddWeight (items coming in) /
    /// ReduceWeight (items going out).
    /// </summary>
    private void BuildWeightText()
    {
        if (_invenWeightBox == null)
        {
            throw new InterludeDataMissingException(
                "control", "InvenWeight", "TradeWnd layout",
                "The load counter box was not resolved, so the percentage has nowhere to print.");
        }

        _invenWeightLabel = _invenWeightBox.Q<Label>("InvenWeightText");
        if (_invenWeightLabel != null)
            return;

        _invenWeightLabel = new Label { name = "InvenWeightText" };
        _invenWeightLabel.pickingMode = PickingMode.Ignore;
        _invenWeightLabel.style.position = Position.Absolute;
        _invenWeightLabel.style.left = 0f;
        _invenWeightLabel.style.top = 0f;
        _invenWeightLabel.style.right = 0f;
        _invenWeightLabel.style.bottom = 0f;
        _invenWeightLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        _invenWeightBox.Add(_invenWeightLabel);
    }

    /// <summary>
    /// <c>NCInvenWeightWnd</c> shows the inventory load as a percentage, moved by the exchange:
    /// <c>ReduceWeight</c> when one of our items leaves the bag, <c>AddWeight</c> when the partner's item
    /// arrives, and <c>ZeroWeight</c> on open / close. The client never invents the number — the load comes
    /// from the player stats the status window already holds, plus what the lists report.
    /// </summary>
    private void RefreshWeight()
    {
        PlayerStats stats = LocalPlayerStats();
        _loadWeight = stats.CurrWeight;
        long max = stats.MaxWeight;

        long current = TradeLoad.Current(_loadWeight, _ownOfferWeight, _partnerOfferWeight);
        SetWeightLabel(TradeLoad.Percent(current, max));
    }

    /// <summary>
    /// The load the status window already holds. <c>DomainPacketServices.LocalPlayer</c> and
    /// <c>ZoneCommands.LocalPlayerInfo</c> are the same player in two shapes; reading both meant the counter
    /// could show one and move by the other. The domain entity wins, the zone snapshot is the fallback for the
    /// frames before the entity exists — and neither being present is a hard failure, not a zeroed gauge.
    /// </summary>
    private static PlayerStats LocalPlayerStats()
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player?.Stats is PlayerStats stats)
            return stats;

        PlayerInfoInterlude info = ZoneCommands.LocalPlayerInfo;
        if (info.Stats != null)
            return info.Stats;

        throw new InterludeDataMissingException(
            "player stats", "CurrWeight/MaxWeight", "DomainPacketServices.LocalPlayer / ZoneCommands.LocalPlayerInfo",
            "TradeWnd.InvenWeight has no load to show.");
    }

    private void SetWeightLabel(int percent)
    {
        _loadPercent = percent;
        if (_invenWeightLabel == null)
        {
            throw new InterludeDataMissingException(
                "control", "InvenWeightText", "TradeWnd layout",
                "The load label was never created, so the percentage cannot be painted.");
        }

        _invenWeightLabel.text = percent + "%";
    }
}
