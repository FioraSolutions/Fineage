using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeWindow : L2PopupWindow
{
    /// <summary>
    /// <c>TradeWnd.uc HandleStartTrade</c>: the exchange plate replaces the inventory, warehouse, private
    /// shop, shop and multi-sell windows (they are hidden, not destroyed) and then shows TradeWnd with the
    /// partner name.
    /// </summary>
    public void ShowWindow(string partnerName)
    {
        // The caller validates the packet name; a blank here would paint the header empty.
        if (string.IsNullOrEmpty(partnerName))
            throw new InterludeDataMissingException(
                "player name", "TradeWnd.TargetName", "TradeWindow.ShowWindow",
                "The exchange plate cannot be shown without the partner name.");

        _partnerName = partnerName;

        HideReplacedWindows();
        base.ShowWindow();

        // Clear() is the TradeWnd.uc Clear reset and blanks TargetName, so the partner name is written after
        // it — setting it first left the exchange header empty for the whole trade.
        Clear();

        if (_targetNameLabel != null)
            _targetNameLabel.text = _partnerName;

        // Clear() just reset the exchange state; the exchange is live from here until it ends.
        _session.Begin();

        RefreshInventoryList();
        RefreshWeight();
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleStartTrade</c> hides the five windows that would sit under the exchange. One
    /// entry point so a later window (or a rebuilt HUD) cannot silently stay on screen.
    /// </summary>
    private void HideReplacedWindows()
    {
        HideIfVisible(InventoryPacketServices.Window);
        HideIfVisible(MerchantPacketServices.Dealer);
        HideIfVisible(MultiSellPacketServices.MultiSell);
    }

    private static void HideIfVisible(L2Window window)
    {
        if (window != null && window.IsWindowVisible)
            window.HideWindow();
    }

    /// <summary><c>TradeWnd.uc Clear</c>.</summary>
    public void Clear()
    {
        ClearOffer(_ownOfferSlots);
        ClearOffer(_partnerOfferSlots);
        InterludeItemGrid.SetFaded(_myList, false);
        InterludeItemGrid.SetFaded(_otherList, false);

        // Confirm flags and the server-close flag belong to one exchange: a leftover true would keep the
        // next trade's OK disabled or swallow the next player cancel.
        _session.Reset();
        _ownOfferWeight = 0;
        // Both counters belong to one exchange: leaving the partner's weight behind carried it into the next
        // trade and the load readout never came back to the real bag weight.
        _partnerOfferWeight = 0;

        // Clear() is the "new exchange" reset, so it wipes the label; the partner name is written after it.
        if (_targetNameLabel != null)
            _targetNameLabel.text = "";

        if (_okButton != null)
            _okButton.SetEnabled(true);

        SetWeightLabel(_loadPercent);
    }

    private static void ClearOffer(List<TradeListSlot> slots)
    {
        for (int i = 0; i < slots.Count; i++)
            slots[i].AssignEmpty();
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeAddItem</c> for <c>destination=myList</c> /
    /// <c>destination=otherList</c>: find the cell carrying the same <c>ServerID</c> and merge the count for
    /// a stackable item, otherwise append a new item. A second packet for the same object never duplicates
    /// the icon.
    /// </summary>
    public void ApplyOwnOfferItem(ItemInstance item) => ApplyOffer(_ownOfferSlots, item, ownSide: true);

    public void ApplyPartnerOfferItem(ItemInstance item) => ApplyOffer(_partnerOfferSlots, item, ownSide: false);

    private void ApplyOffer(List<TradeListSlot> slots, ItemInstance item, bool ownSide)
    {
        if (item == null)
        {
            throw new InterludeDataMissingException(
                "item", "null", ownSide ? "TradeWnd.MyList" : "TradeWnd.OtherList",
                "The offer packet carried no item, so the list cannot be updated.");
        }

        // The bag is the zone's: TradeWnd.uc never removes an item from InventoryList when it enters MyList,
        // it waits for HandleTradeUpdateInventoryItem "delete". Removing it here made the item disappear from
        // the bag the moment it was offered and then reappear on the next InventoryChanged refresh.
        int index = FindByObjectId(slots, item.ObjectId);
        long before = 0;
        if (index >= 0)
        {
            TradeListSlot existing = slots[index];
            before = ItemWeight(existing.Item);
            existing.AssignItem(item);
        }
        else
        {
            TradeListSlot empty = FirstEmpty(slots);
            if (empty == null)
            {
                throw new InterludeDataMissingException(
                    "list cell", ownSide ? "MyList" : "OtherList", "TradeWnd layout",
                    "The list is full and objectId " + item.ObjectId + " (itemId " + item.ItemId
                    + ") has no cell.");
            }

            empty.AssignItem(item);
        }

        // TradeWnd.uc HandleTradeAddItem moves ItemNum * Weight: a stack of 50 weighs fifty pieces, not one.
        ApplyOfferDelta(ItemWeight(item) - before, ownSide);
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeAddItem</c>: MyList <c>ReduceWeight</c> (our item leaves the bag) and
    /// OtherList <c>AddWeight</c> (their item comes in) both move the same InvenWeight readout. The delta is
    /// the weight of the offered pieces, so a stack update moves it by the difference, not by a whole stack.
    /// </summary>
    private void ApplyOfferDelta(long weight, bool ownSide)
    {
        if (ownSide)
            _ownOfferWeight += weight;
        else
            _partnerOfferWeight += weight;

        RefreshWeight();
    }

    /// <summary><c>TradeWnd.uc HandleTradeDone</c>: the exchange is over, the plate closes.</summary>
    public void ApplyTradeDone()
    {
        // The zone ended the session; HideWindow must not send RequestTradeDone back for it.
        _session.BeginServerClose();
        HideWindow();
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeOtherOK</c>: the partner pressed OK and their offer list greys out.
    /// </summary>
    public void SetPartnerConfirmState(bool confirmed)
    {
        _session.SetPartnerConfirmed(confirmed);
        InterludeItemGrid.SetFaded(_otherList, confirmed);
    }

    /// <summary><c>TradeWnd.uc OnClickButton OKButton</c>: MyList greys out and the confirm is sent.</summary>
    public void SetOwnConfirmState(bool confirmed)
    {
        _session.SetOwnConfirmed(confirmed);
        InterludeItemGrid.SetFaded(_myList, confirmed);
        if (_okButton != null)
            _okButton.SetEnabled(!confirmed);
    }

    private static int FindByObjectId(List<TradeListSlot> slots, int objectId)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            ItemInstance item = slots[i].Item;
            if (item != null && item.ObjectId == objectId)
                return i;
        }

        return -1;
    }

    private static TradeListSlot FirstEmpty(List<TradeListSlot> slots)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
                return slots[i];
        }

        return null;
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeAddItem</c> weight of one row: <c>ItemNum * Weight</c>. The old code returned
    /// the template weight alone, so a stack of 50 pieces counted as one.
    /// </summary>
    private static long ItemWeight(ItemInstance item)
    {
        if (item == null)
        {
            throw new InterludeDataMissingException(
                "item", "null", "TradeWnd.InvenWeight",
                "There is no item to weigh.");
        }

        if (item.ItemData == null || item.ItemData.Itemgrp == null)
        {
            throw new InterludeDataMissingException(
                "item template", "itemId " + item.ItemId, "ItemTable",
                "objectId " + item.ObjectId + " has no weight template, so the load counter cannot move.");
        }

        return TradeLoad.ItemWeight(item.Count, item.ItemData.Itemgrp.Weight);
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeUpdateInventoryItem</c>: add / update / delete for InventoryList. The
    /// inventory packet path also raises <c>OnInventoryChanged</c>, so this only exists for the trade lists
    /// that the server moves before the bag settles.
    /// </summary>
    public void RefreshInventoryList()
    {
        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            throw new InterludeDataMissingException(
                "inventory", "PlayerInventory", "InventoryPacketServices",
                "InventoryList has no source, so the bag would stay empty.");
        }

        List<ItemInstance> items = inventory.GetPlayerInvetoryToList();
        for (int i = 0; i < _inventorySlots.Count; i++)
            _inventorySlots[i].AssignItem(i < items.Count ? items[i] : null);
    }
}
