public partial class EnchantWindow
{
    public ItemInstance GetItemByPosition(int position)
    {
        if (position == 0)
            return _scrollItem;
        if (position == 1)
            return _selectItem;
        return null;
    }

    private void SetSelectedCellCrystal(ItemGrade itemGrade)
    {
        int crystalId = ItemEnchantSessionState.CrystalItemIdForGrade(itemGrade);
        if (crystalId <= 0)
            return;

        int slotIndex = _session.SelectedIndex;
        if (slotIndex < 0 || slotIndex >= _slots.Count)
            return;

        var crystal = new ItemInstance(
            -1, crystalId, ItemLocation.Inventory, slotIndex, 1,
            ItemCategory.Item, false, ItemSlot.none, 0, 9999);
        _slots[slotIndex].AssignItem(crystal);
    }
}
