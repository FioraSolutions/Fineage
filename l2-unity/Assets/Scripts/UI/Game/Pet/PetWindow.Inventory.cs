using System;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PetWindow
{
    const int SysMsgMoveQuantity = 72;
    const int DialogPetGiveItemCount = DialogBoxIds.PetGiveItemCount;

    PetInventorySlot[] _inventorySlots;
    int _pendingGiveBagObjectId;

    void BindPetInventoryGrid(VisualElement plate)
    {
        VisualElement grid = plate?.Q<VisualElement>("PetInvenWnd");
        if (grid == null)
            return;

        _inventorySlots = new PetInventorySlot[PetInventoryConstants.VisibleSlotCount];
        for (int i = 0; i < _inventorySlots.Length; i++)
        {
            VisualElement cell = grid.Q<VisualElement>(InterludeItemGrid.CellName(i));
            if (cell == null)
            {
                Debug.LogError("[PetWnd] PetInvenWnd." + InterludeItemGrid.CellName(i) + " missing after layout.");
                continue;
            }

            _inventorySlots[i] = new PetInventorySlot(i, cell, OnPetInventoryUseItem);
        }
    }

    void Update()
    {
        PetInventoryCommandGate.Tick(Time.unscaledTime);
    }

    public bool HasActivePet() =>
        _info != null && _info.ObjectId > 0 && _info.Kind == SummonKindNet.Pet && !_info.Dead;

    void OnPetInventoryUseItem(int objectId)
    {
        PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.UseItem, objectId, 1);
    }

    void ClearInventory()
    {
        if (_inventorySlots == null)
            return;

        for (int i = 0; i < _inventorySlots.Length; i++)
            _inventorySlots[i]?.AssignEmpty();
    }

    void PaintInventory()
    {
        if (_inventorySlots == null)
            BindPetInventoryGrid(_petPlate);

        for (int i = 0; i < _inventorySlots?.Length; i++)
            _inventorySlots[i]?.AssignEmpty();

        if (_inventory == null || _inventory.Items == null)
            return;

        if (_info != null && _inventory.PetObjectId != 0 && _inventory.PetObjectId != _info.ObjectId)
            return;

        PetItemNet[] items = _inventory.Items;
        if (items.Length > PetInventoryConstants.VisibleSlotCount)
        {
            Debug.LogError(
                "[PetWnd] pet inventory has " + items.Length + " items but PetInvenWnd shows only "
                + PetInventoryConstants.VisibleSlotCount
                + " slots (aCis Interlude C6 MaximumSlotsForPet = 12).");
        }

        int count = Math.Min(items.Length, PetInventoryConstants.VisibleSlotCount);
        for (int i = 0; i < count; i++)
        {
            PetItemNet item = items[i];
            if (item == null || _inventorySlots[i] == null)
                continue;

            AbstractItem data = TablePacketServices.Items != null ? TablePacketServices.Items.GetItem(item.ItemId) : null;
            if (data == null)
                Debug.LogError("[PetWnd] pet inventory item id " + item.ItemId + " is missing from the item table.");
            else
                _inventorySlots[i].Assign(item, data);
        }
    }

    internal void DismissGiveQuantityDialog()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Dialog;
        if (dialog != null && dialog.IsShowing(DialogPetGiveItemCount))
            dialog.HideWindow();
        _pendingGiveBagObjectId = 0;
    }

    internal void RequestGiveFromBag(ItemInstance item)
    {
        if (item == null)
            return;
        if (!HasActivePet())
            return;

        if (item.Count > 1)
        {
            _pendingGiveBagObjectId = item.ObjectId;
            DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
            bool asked = dialog.ShowNumberPad(
                DialogPetGiveItemCount,
                item.Count,
                InterludeSystemMsgFormat.Format(SysMsgMoveQuantity, ItemDisplayName(item)),
                OnGiveCountConfirmed,
                OnGiveCountCancelled);
            if (!asked)
            {
                Debug.LogWarning(
                    "[PetWnd] stack count for bag objectId " + item.ObjectId + " was not asked: DialogBox is busy.");
                _pendingGiveBagObjectId = 0;
            }
            return;
        }

        PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.GiveItem, item.ObjectId, 1);
    }

    internal void RequestTakeFromPet(PetInventorySlot slot)
    {
        if (slot == null || slot.IsEmpty)
            return;
        if (!HasActivePet())
            return;

        if (slot.StackCount > 1)
        {
            DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
            int objectId = slot.ObjectId;
            bool asked = dialog.ShowNumberPad(
                DialogPetGiveItemCount,
                slot.StackCount,
                InterludeSystemMsgFormat.Format(SysMsgMoveQuantity, slot.Name),
                (_, count) => ConfirmTakeFromPet(objectId, count),
                id => { if (id == DialogPetGiveItemCount) { } });
            if (!asked)
                Debug.LogWarning("[PetWnd] take count for pet objectId " + slot.ObjectId + " was not asked: DialogBox is busy.");
            return;
        }

        PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.TakeItem, slot.ObjectId, 1);
    }

    void OnGiveCountConfirmed(int dialogId, int count)
    {
        if (dialogId != DialogPetGiveItemCount)
            return;

        int bagObjectId = _pendingGiveBagObjectId;
        _pendingGiveBagObjectId = 0;

        if (!HasActivePet())
            return;

        ItemInstance item = InventoryPacketServices.Inventory != null
            ? InventoryPacketServices.Inventory.GetItem(bagObjectId)
            : null;
        if (item == null)
            return;

        if (!PetInventoryGiveValidation.TryValidateTransferCount(count, item.Count, out int accepted))
            return;

        PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.GiveItem, bagObjectId, accepted);
    }

    void OnGiveCountCancelled(int dialogId)
    {
        if (dialogId != DialogPetGiveItemCount)
            return;
        _pendingGiveBagObjectId = 0;
    }

    void ConfirmTakeFromPet(int petObjectId, int count)
    {
        if (!HasActivePet())
            return;

        int stack = 0;
        if (_inventory?.Items != null)
        {
            for (int i = 0; i < _inventory.Items.Length; i++)
            {
                PetItemNet item = _inventory.Items[i];
                if (item != null && item.ObjectId == petObjectId)
                {
                    stack = item.Count;
                    break;
                }
            }
        }

        if (!PetInventoryGiveValidation.TryValidateTransferCount(count, stack, out int accepted))
            return;

        PetWindowPacketServices.TrySendItemCommand(SummonCommandKind.TakeItem, petObjectId, accepted);
    }

    static string ItemDisplayName(ItemInstance item)
    {
        if (item?.ItemData?.ItemName == null)
        {
            Debug.LogError("[PetWnd] bag item objectId " + item?.ObjectId + " has no ItemName for the count question.");
            return "";
        }

        return NetEnchant.WithLevel(item.ItemData.ItemName.DisplayName, item.EnchantLevel);
    }
}