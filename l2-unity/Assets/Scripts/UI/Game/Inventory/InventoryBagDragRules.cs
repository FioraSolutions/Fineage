/// <summary>
/// InventoryWnd bag drag rules shared by <see cref="L2SlotManager"/> (InventoryItem vs QuestItem pages).
/// </summary>
public static class InventoryBagDragRules
{
    public static bool BlocksCrossTab(InventorySlot source, InventorySlot target)
    {
        if (source == null || target == null)
            return false;
        InventoryTab sourceTab = source.OwningTab;
        InventoryTab targetTab = target.OwningTab;
        if (sourceTab == null || targetTab == null)
            return false;
        return sourceTab.IsQuestBag != targetTab.IsQuestBag;
    }
}