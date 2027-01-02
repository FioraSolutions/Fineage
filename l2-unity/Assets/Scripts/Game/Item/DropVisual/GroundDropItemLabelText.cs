using UnityEngine;

/// <summary>
/// Interlude ground-drop overhead text: item name (stack count when &gt; 1) or formatted Adena amount.
/// </summary>
public static class GroundDropItemLabelText
{
    const int AdenaItemId = 57;

    public static string Format(ItemEntity item)
    {
        if (item == null)
            return null;

        int itemId = item.ItemId;
        if (itemId <= 0)
        {
            Debug.LogError("[GroundDropLabel] ground item has invalid itemId; label skipped.");
            return null;
        }

        if (IsAdena(itemId))
            return FormatAdenaAmount(item.Count);

        string name = ResolveItemDisplayName(itemId);
        if (string.IsNullOrEmpty(name))
            return null;

        if (item.Stackable && item.Count > 1)
            return name + " (" + item.Count + ")";

        return name;
    }

    public static bool IsAdena(int itemId) => itemId == AdenaItemId;

    static string FormatAdenaAmount(int count)
    {
        if (count <= 0)
        {
            Debug.LogError("[GroundDropLabel] adena drop has non-positive count=" + count + "; label skipped.");
            return null;
        }

        return ToolTipsUtils.ConvertToPrice(count);
    }

    static string ResolveItemDisplayName(int itemId)
    {
        ItemNameTable names = TablePacketServices.ItemNames;
        if (names == null)
        {
            Debug.LogError(
                "[GroundDropLabel] ItemName table is missing; cannot label ground itemId=" + itemId + ".");
            return null;
        }

        ItemName row = names.GetItemName(itemId);
        if (row == null || string.IsNullOrEmpty(row.Name))
        {
            Debug.LogError(
                "[GroundDropLabel] item name missing for itemId=" + itemId + "; ground label skipped.");
            return null;
        }

        return row.Name;
    }
}