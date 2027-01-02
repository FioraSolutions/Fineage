/// <summary>Inventory tab and chrome labels for native <see cref="InventoryWindow"/> (Interlude InventoryWnd).</summary>
public static class InventoryWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/Inventory/InventoryWindow";

    /// <summary>InventoryWnd tab buttonName ids from interface.xdat.</summary>
    public const int SysstringTabItem = 2;
    public const int SysstringTabQuest = 118;

    /// <summary>CrystallizeButton tooltip (sysstring 891 Crystallization).</summary>
    public const int SysstringCrystallizeTooltip = 891;

    public const string UiKeyTrashTooltip = "ui.inventory.tooltip.trash";

    public static readonly (string TabNameKey, int SysstringId)[] TabSysstrings =
    {
        ("Items", SysstringTabItem),
        ("Quest", SysstringTabQuest),
        ("Quests", SysstringTabQuest),
    };
}