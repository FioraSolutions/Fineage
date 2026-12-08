using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeWindow : L2PopupWindow
{
    /// <summary><c>TradeWnd.uc</c> sysstrings: 72 = "How many of your $s1(s) do you wish to move?".</summary>
    private const int SysMsgMoveQuantity = 72;

    /// <summary>
    /// <c>TradeWnd.uc OnClickButton OKButton</c>: grey our list and tell the zone we accept.
    /// </summary>
    private void OnOkClicked()
    {
        if (_ownConfirmed)
            return;

        SetOwnConfirmState(true);
        SendTradeDone(true);
    }

    /// <summary>
    /// <c>TradeWnd.uc OnClickButton CancelButton</c> → <c>RequestTradeDone(false)</c>.
    /// </summary>
    private void OnCancelClicked()
    {
        SendTradeDone(false);
        base.HideWindow();
    }

    /// <summary>
    /// <c>TradeWnd.uc OnSendPacketWhenHiding</c>: a closing plate still ends the exchange on the zone, so a
    /// walk-away / teleport / death cannot leave the partner waiting.
    /// </summary>
    public override void HideWindow()
    {
        SendTradeDone(false);
        base.HideWindow();
    }

    private static void SendTradeDone(bool confirm)
    {
        ZoneCommands.Send(new TradeDoneCommand(confirm ? 1 : 0));
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleMoveButton</c>: the single selected InventoryList row goes to MyList.
    /// </summary>
    private void OnMoveClicked()
    {
        TradeListSlot selected = SelectedInventorySlot();
        if (selected == null || selected.IsEmpty)
            return;

        RequestAddTradeItem(selected.Item);
    }

    /// <summary>
    /// <c>TradeWnd.uc OnDBClickItem</c>: a double click on InventoryList offers the item.
    /// </summary>
    private void OnListDoubleClick(int index, string listName)
    {
        if (listName != InventoryListName)
            return;

        TradeListSlot slot = null;
        for (int i = 0; i < _inventorySlots.Count; i++)
        {
            if (_inventorySlots[i].Position == index)
            {
                slot = _inventorySlots[i];
                break;
            }
        }

        if (slot == null || slot.IsEmpty)
            return;

        RequestAddTradeItem(slot.Item);
    }

    /// <summary>
    /// <c>TradeWnd.uc RequestAddTradeItem</c> with the count step from OnDBClickItem / HandleMoveButton:
    /// one piece goes straight away, a stack asks for the count on the shared DialogBox (style 6).
    /// </summary>
    private void RequestAddTradeItem(ItemInstance item)
    {
        if (item == null)
            return;

        if (item.Count > 1)
        {
            DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
            if (dialog == null)
            {
                Debug.LogError("[Trade] DialogBox is unavailable — the stack count cannot be asked.");
                return;
            }

            dialog.ShowNumberPad(
                DialogBoxIds.TradeItemCount,
                item.Count,
                DialogBoxWindow.FormatSystemMessage(SysMsgMoveQuantity, ItemDisplayName(item)),
                (count, value) => SendAddTradeItem(item, value),
                null);
            return;
        }

        SendAddTradeItem(item, 1);
    }

    /// <summary><c>RequestAddTradeItem(ServerID, Num)</c>; the zone clamps the count to the stack it holds.</summary>
    private static void SendAddTradeItem(ItemInstance item, int count)
    {
        int requestCount = count > 0 ? count : 1;
        ZoneCommands.Send(new AddTradeItemCommand(0, item.ObjectId, requestCount));
    }

    private static string ItemDisplayName(ItemInstance item)
    {
        if (item?.ItemData?.ItemName == null)
            return "";
        return NetEnchant.WithLevel(item.ItemData.ItemName.DisplayName, item.EnchantLevel);
    }

    /// <summary>
    /// <c>UIAPI_ITEMWINDOW.GetSelectedNum("TradeWnd.InventoryList")</c>: the row the player last pressed.
    /// </summary>
    private TradeListSlot SelectedInventorySlot()
    {
        if (_selectedInventoryIndex < 0 || _selectedInventoryIndex >= _inventorySlots.Count)
            return null;
        return _inventorySlots[_selectedInventoryIndex];
    }

    private int _selectedInventoryIndex = -1;
}
