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
        _partnerName = partnerName ?? "";

        HideReplacedWindows();
        base.ShowWindow();

        if (_targetNameLabel != null)
            _targetNameLabel.text = _partnerName;

        Clear();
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
        SetListFaded(_myList, false);
        SetListFaded(_otherList, false);

        _ownConfirmed = false;
        _partnerConfirmed = false;
        _ownOfferWeight = 0;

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
            return;

        if (ownSide)
        {
            // The item left the bag: its InventoryList cell goes away. The zone also pushes
            // TradeUpdateInventoryItem delete; removing it here keeps the list right when that is late.
            RemoveInventoryItem(item.ObjectId);
        }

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
                Debug.LogError(
                    "[Trade] " + (ownSide ? "MyList" : "OtherList") + " is full and objectId "
                    + item.ObjectId + " (itemId " + item.ItemId + ") has no cell — the exchange plate "
                    + "is out of space.");
                return;
            }

            empty.AssignItem(item);
        }

        ApplyOfferDelta(ItemWeight(item) - before, ownSide);
    }

    /// <summary><c>TradeOwnAdd</c> removal: the zone may retract or shrink an offered stack.</summary>
    public void RemoveOfferItem(int objectId)
    {
        int index = FindByObjectId(_ownOfferSlots, objectId);
        if (index >= 0)
        {
            long before = ItemWeight(_ownOfferSlots[index].Item);
            _ownOfferSlots[index].AssignEmpty();
            ApplyOfferDelta(-before, ownSide: true);
        }

        int partnerIndex = FindByObjectId(_partnerOfferSlots, objectId);
        if (partnerIndex >= 0)
        {
            long before = ItemWeight(_partnerOfferSlots[partnerIndex].Item);
            _partnerOfferSlots[partnerIndex].AssignEmpty();
            ApplyOfferDelta(-before, ownSide: false);
        }
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeAddItem</c>: MyList <c>ReduceWeight</c> (our item leaves the bag) and
    /// OtherList <c>AddWeight</c> (their item comes in) both move the same InvenWeight readout.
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
        HideWindow();
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeOtherOK</c>: the partner pressed OK and their offer list greys out.
    /// </summary>
    public void SetPartnerConfirmState(bool confirmed)
    {
        _partnerConfirmed = confirmed;
        SetListFaded(_otherList, confirmed);
    }

    /// <summary><c>TradeWnd.uc OnClickButton OKButton</c>: MyList greys out and the confirm is sent.</summary>
    public void SetOwnConfirmState(bool confirmed)
    {
        _ownConfirmed = confirmed;
        SetListFaded(_myList, confirmed);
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

    private static long ItemWeight(ItemInstance item)
    {
        if (item == null || item.ItemData == null || item.ItemData.Itemgrp == null)
            return 0L;
        return item.ItemData.Itemgrp.Weight;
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
            Debug.LogError("[Trade] PlayerInventory is not bound — InventoryList stays empty.");
            return;
        }

        List<ItemInstance> items = inventory.GetPlayerInvetoryToList();
        for (int i = 0; i < _inventorySlots.Count; i++)
            _inventorySlots[i].AssignItem(i < items.Count ? items[i] : null);
    }

    private void RemoveInventoryItem(int objectId)
    {
        for (int i = 0; i < _inventorySlots.Count; i++)
        {
            ItemInstance item = _inventorySlots[i].Item;
            if (item != null && item.ObjectId == objectId)
            {
                _inventorySlots[i].AssignEmpty();
                return;
            }
        }
    }
}
