using System.Collections.Generic;
using UnityEngine;

public partial class EnchantWindow : L2PopupWindow
{
    public void AddEnchantItem(int objectId)
    {
        if (_state.IsZoneWire && (objectId <= 0 || objectId == _state.ScrollObjectId))
            return;
        if (_state.CurrentPhase != InterludeItemEnchantWnd.Phase.Selecting)
            return;

        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            Debug.LogError("[ItemEnchantWnd] AddEnchantItem has no inventory model.");
            return;
        }

        ItemInstance itemInstance = inventory.GetItem(objectId);
        if (itemInstance == null)
        {
            Dictionary<int, ItemInstance> worn = inventory.GetPlayerEquipInventory();
            if (worn != null)
                worn.TryGetValue(objectId, out itemInstance);
        }

        if (itemInstance == null)
        {
            Debug.LogError("[ItemEnchantWnd] enchant objectId " + objectId + " is not in the inventory.");
            return;
        }

        int slotIndex = FindOrInsertSlot(itemInstance);
        if (slotIndex >= 0 && slotIndex < _slots.Count)
            SelectSlot(_slots[slotIndex]);
    }

    private int FindOrInsertSlot(ItemInstance item)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (!_slots[i].IsEmpty && _slots[i].ObjectId == item.ObjectId)
                return i;
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsEmpty)
            {
                _slots[i].AssignItem(item);
                return i;
            }
        }

        if (_slots.Count > 0)
        {
            _slots[0].AssignItem(item);
            return 0;
        }

        return -1;
    }

    private void OnSlotSelected(EnchantSlot slot)
    {
        if (_state.CurrentPhase != InterludeItemEnchantWnd.Phase.Selecting)
            return;
        SelectSlot(slot);
    }

    private void OnSlotDoubleClicked(EnchantSlot slot)
    {
        if (_state.CurrentPhase != InterludeItemEnchantWnd.Phase.Selecting)
            return;
        SelectSlot(slot);
        OnOkClicked();
    }

    private void SelectSlot(EnchantSlot slot)
    {
        if (slot == null || slot.IsEmpty || slot.ItemInstance == null)
            return;

        if (_selectedSlotIndex >= 0 && _selectedSlotIndex < _slots.Count && _selectedSlotIndex != slot.Position)
            _slots[_selectedSlotIndex].UnSelectSlot();

        if (!_state.SelectTarget(slot.ItemInstance.ObjectId))
            return;

        _selectedSlotIndex = slot.Position;
        _selectItem = slot.ItemInstance;
        slot.SetSelectedVisual(true);

        if (_textLabel != null)
            _textLabel.text = NetEnchant.WithLevel(_selectItem.GetName(), _selectItem.EnchantLevel);
    }

    private void OnOkClicked()
    {
        if (_state.CurrentPhase != InterludeItemEnchantWnd.Phase.Selecting)
            return;

        if (_selectItem == null || !_state.BeginConfirm())
        {
            if (_textLabel != null)
                _textLabel.text = ResolvePromptText();
            return;
        }

        EnchantInventoryRevealPolicy.BeginRoll();
        if (_state.IsZoneWire)
        {
            ZoneCommands.Send(new ZoneEnchantConfirmCommand(_selectItem.ObjectId));
            return;
        }

        RequestEnchantItem(_selectItem.ObjectId);
    }

    private void OnCancelClicked()
    {
        if (_state.CurrentPhase == InterludeItemEnchantWnd.Phase.AwaitingServer)
            ItemEnchantPacketServices.ReleaseInventoryReveal();

        if (_state.IsZoneWire)
        {
            HideWindow();
            return;
        }

        RequestEnchantItem(-1);
        HideWindow();
    }

    private static string ResolveSysString(int id, string fallback)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table != null)
        {
            string value = table.Get(id);
            if (!string.IsNullOrEmpty(value))
                return value;
        }
        return fallback;
    }

    private static string ResolvePromptText()
    {
        return ResolveSysString(InterludeItemEnchantWnd.SysStringPrompt, InterludeItemEnchantWnd.DefaultPromptText);
    }
}
