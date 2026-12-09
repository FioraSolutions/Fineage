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
        // TradeWnd.uc OnClickButton OKButton: one confirm per exchange, the button then disables.
        if (!_session.ConfirmOwn())
            return;

        SetOwnConfirmState(true);
        SendTradeDone(true);
    }

    /// <summary>
    /// <c>TradeWnd.uc OnClickButton CancelButton</c> → <c>RequestTradeDone(false)</c>.
    /// </summary>
    private void OnCancelClicked()
    {
        // Cancel is a player close: the override HideWindow is the one place that sends
        // RequestTradeDone(false), and only while the exchange is live (TradeSessionState).
        HideWindow();
    }

    /// <summary>
    /// <c>TradeWnd.uc OnSendPacketWhenHiding</c>: a plate the <b>player</b> closes still ends the exchange on
    /// the zone, so a walk-away / teleport / death cannot leave the partner waiting.
    /// <para>
    /// A close the zone itself ordered (<c>HandleTradeDone</c> → <c>UIAPI_WINDOW.HideWindow</c>) must not send
    /// <c>RequestTradeDone</c> back: <see cref="ApplyTradeDone"/> clears the flag first, so the session that is
    /// already over is not cancelled a second time (the zone had no session left to cancel, and the packet
    /// raced the next trade).
    /// </para>
    /// </summary>
    public override void HideWindow()
    {
        // The session decides: a live exchange the player closed sends RequestTradeDone, a HUD-load hide and a
        // close the zone ordered (ApplyTradeDone ran BeginServerClose first) send nothing.
        if (_session.ConsumePlayerClose())
            SendTradeDone(false);
        base.HideWindow();
    }

    private void SendTradeDone(bool confirm)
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
    /// <para>
    /// Also the drop path (<c>TradeWnd.uc OnDropItem</c>): <see cref="L2SlotManager"/> hands a bag row here
    /// so the Move button, the double click and the drag all ask the same question and send the same packet.
    /// </para>
    /// </summary>
    internal void RequestAddTradeItem(ItemInstance item)
    {
        if (item == null)
        {
            throw new InterludeDataMissingException(
                "item", "null", "TradeWnd.RequestAddTradeItem",
                "There is no item to offer.");
        }

        if (item.Count > 1)
        {
            DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
            bool asked = dialog.ShowNumberPad(
                DialogBoxIds.TradeItemCount,
                item.Count,
                InterludeSystemMsgFormat.Format(SysMsgMoveQuantity, ItemDisplayName(item)),
                (count, value) => SendAddTradeItem(item, value),
                null);
            if (!asked)
            {
                // Another dialog owns the modal. This is the retail DialogBox.uc "in use" branch, not missing
                // data: log it and offer nothing, so the click never throws out of the input handler.
                Debug.LogWarning(
                    "[Trade] stack count for objectId " + item.ObjectId + " (itemId " + item.ItemId
                    + ") was not asked: DialogBox is busy with another question.");
            }
            return;
        }

        SendAddTradeItem(item, 1);
    }

    /// <summary><c>RequestAddTradeItem(ServerID, Num)</c>; the zone clamps the count to the stack it holds.</summary>
    private static void SendAddTradeItem(ItemInstance item, int count)
    {
        if (item == null)
        {
            throw new InterludeDataMissingException(
                "item", "null", "TradeWnd.RequestAddTradeItem",
                "There is no item to offer, so no AddTradeItem can be sent.");
        }

        if (count <= 0)
        {
            // TradeWnd.uc never sends a zero: the number pad clamps to the stack and numC writes "0" only
            // inside the edit box.
            throw new InterludeDataMissingException(
                "count", count.ToString(), "TradeWnd.RequestAddTradeItem",
                "Refusing to offer objectId " + item.ObjectId + " (itemId " + item.ItemId
                + "): a trade row needs at least one piece.");
        }

        ZoneCommands.Send(new AddTradeItemCommand(0, item.ObjectId, count));
    }

    private static string ItemDisplayName(ItemInstance item)
    {
        if (item?.ItemData?.ItemName == null)
        {
            throw new InterludeDataMissingException(
                "item name", item != null ? "itemId " + item.ItemId : "null", "ItemNameTable",
                "The count question cannot name the item it is asking about.");
        }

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
