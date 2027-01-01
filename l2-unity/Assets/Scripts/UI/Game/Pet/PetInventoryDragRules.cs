using Fineage.Net.Contract;

/// <summary>
/// PetWnd.uc / InventoryWnd.uc drag pairs mapped to <see cref="SummonCommandKind"/> item commands (#3003).
/// </summary>
public static class PetInventoryDragRules
{
    public static bool TryResolveGiveFromBag(SlotType sourceType, SlotType targetType, out SummonCommandKind kind)
    {
        kind = default;
        if (sourceType != SlotType.Inventory && sourceType != SlotType.InventoryBis)
            return false;
        if (targetType != SlotType.PetInventory)
            return false;
        kind = SummonCommandKind.GiveItem;
        return true;
    }

    public static bool TryResolveTakeToBag(SlotType sourceType, SlotType targetType, out SummonCommandKind kind)
    {
        kind = default;
        if (sourceType != SlotType.PetInventory)
            return false;
        if (targetType != SlotType.Inventory && targetType != SlotType.InventoryBis)
            return false;
        kind = SummonCommandKind.TakeItem;
        return true;
    }
}