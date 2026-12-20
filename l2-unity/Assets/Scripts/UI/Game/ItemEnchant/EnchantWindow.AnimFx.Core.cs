public partial class EnchantWindow
{
    public ItemInstance GetItemByPosition(int position)
    {
        if (position >= 0 && position < _slots.Count)
            return _slots[position].ItemInstance;
        return null;
    }

    private void SetIconGradeCrystal(ItemInstance item)
    {
        if (item == null || _selectedSlotIndex < 0 || _selectedSlotIndex >= _slots.Count)
            return;

        int crystalId = _pendingZoneResult.CrystalItemId;
        if (crystalId <= 0)
            crystalId = InterludeItemEnchantWnd.CrystalItemIdForGrade(GetSafeGrade(item).ToString());
        if (crystalId <= 0)
            return;

        int crystalCount = _pendingZoneResult.CrystalCount > 0 ? _pendingZoneResult.CrystalCount : 1;
        _slots[_selectedSlotIndex].AssignItem(
            new ItemInstance(-1, crystalId, ItemLocation.Inventory, _selectedSlotIndex, crystalCount, ItemCategory.Item, false, ItemSlot.none, 0, 9999));
    }
}
