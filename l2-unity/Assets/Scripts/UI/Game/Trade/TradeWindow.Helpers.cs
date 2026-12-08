using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeWindow : L2PopupWindow
{
    private const int SysMsgDialogOk = 1337;
    private const int SysMsgDialogCancel = 1342;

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

        OnCenterScreen(root);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (!InterludeWindowLayout.Apply(_windowEle, LayoutName))
        {
            Debug.LogError(
                "[Trade] Interlude window '" + LayoutName + "' is not in WindowLayouts.json — the exchange "
                + "window has no retail plate, lists or buttons.");
            return;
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
            Debug.LogError(
                "[Trade] TradeWnd ItemWindows are missing after the layout pass (InventoryList="
                + (_inventoryList != null) + ", MyList=" + (_myList != null) + ", OtherList="
                + (_otherList != null) + ").");
            return;
        }

        BindList(_inventoryList, InventoryListName, _inventorySlots);
        BindList(_myList, MyListName, _ownOfferSlots);
        BindList(_otherList, OtherListName, _partnerOfferSlots);

        if (_targetNameLabel == null)
            Debug.LogError("[Trade] TradeWnd.TargetName is missing after the layout pass.");
        if (_invenWeightBox == null)
            Debug.LogError("[Trade] TradeWnd.InvenWeight is missing after the layout pass.");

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
            Debug.LogError("[Trade] TradeWnd." + listName + " has no ItemWindow cells to bind.");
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
            Debug.LogError("[Trade] TradeWnd." + controlName + " is missing after the layout pass.");
            return;
        }

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.clicked += onClick;
    }

    /// <summary>
    /// Interlude button faces carry no text: <c>DialogBox.uc OnLoad</c> calls
    /// <c>SetButtonName(1337, 1342)</c> and NCCalculate paints the sysstring over the <c>btn1_normal</c>
    /// face. The same two strings label this window's OK / Cancel.
    /// </summary>
    private void ApplyButtonLabels()
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null)
        {
            Debug.LogError("[Trade] SystemMessageTable is missing — the OK / Cancel buttons stay unlabelled.");
            return;
        }

        SetButtonLabel(_okButton, table.GetSystemMessage(SysMsgDialogOk));
        SetButtonLabel(_cancelButton, table.GetSystemMessage(SysMsgDialogCancel));
    }

    private static void SetButtonLabel(Button button, SystemMessageDat message)
    {
        if (button == null)
            return;

        string text = message != null ? message.Message : "";
        if (string.IsNullOrEmpty(text))
        {
            Debug.LogError("[Trade] dialog button sysstring is missing from the message table.");
            return;
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
        {
            label = new Label { name = "ButtonLabel" };
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.top = 0f;
            label.style.right = 0f;
            label.style.bottom = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.Add(label);
        }

        label.text = text;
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
            return;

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
    /// <c>UIAPI_ITEMWINDOW.SetFaded</c>: the list greys out after either side confirms
    /// (TradeWnd.uc OnClickButton sets MyList faded, HandleTradeOtherOK does OtherList).
    /// </summary>
    private void SetListFaded(VisualElement host, bool faded)
    {
        if (host == null)
            return;
        if (faded)
            host.AddToClassList(InterludeItemGrid.FadedClass);
        else
            host.RemoveFromClassList(InterludeItemGrid.FadedClass);
    }

    /// <summary>
    /// <c>NCInvenWeightWnd</c> shows the inventory load as a percentage, moved by the exchange:
    /// <c>ReduceWeight</c> when one of our items leaves the bag, <c>AddWeight</c> when the partner's item
    /// arrives, and <c>ZeroWeight</c> on open / close. The client never invents the number — the load comes
    /// from the player stats the status window already holds, plus what the lists report.
    /// </summary>
    private void RefreshWeight()
    {
        long max = 0;
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player?.Stats is PlayerStats stats)
        {
            _loadWeight = stats.CurrWeight;
            max = stats.MaxWeight;
        }
        else
        {
            PlayerInfoInterlude info = ZoneCommands.LocalPlayerInfo;
            if (info.Stats != null)
            {
                _loadWeight = info.Stats.CurrWeight;
                max = info.Stats.MaxWeight;
            }
        }

        long current = _loadWeight - _ownOfferWeight + _partnerOfferWeight;
        _loadPercent = max > 0
            ? Mathf.Clamp((int)(current * 100L / max), 0, 100)
            : 0;
        SetWeightLabel(_loadPercent);
    }

    private void SetWeightLabel(int percent)
    {
        _loadPercent = percent;
        if (_invenWeightLabel != null)
            _invenWeightLabel.text = percent + "%";
    }
}
