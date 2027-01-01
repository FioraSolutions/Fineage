using Fineage.Net.Contract;

/// <summary>Zone → client bag / warehouse slot caps from <see cref="NetOpcode.ExStorageMaxCount"/>.</summary>
public static class NetStorageLimits
{
    public static int InventoryLimit { get; private set; }
    public static int WarehouseLimit { get; private set; }
    public static int FreightLimit { get; private set; }
    public static int PrivateSellLimit { get; private set; }
    public static int PrivateBuyLimit { get; private set; }
    public static int DwarfRecipeLimit { get; private set; }
    public static int CommonRecipeLimit { get; private set; }

    public static bool HasInventoryLimit { get; private set; }

    public static void Apply(ExStorageMaxCountNetMsg msg)
    {
        if (msg == null)
            return;
        InventoryLimit = msg.InventoryLimit;
        WarehouseLimit = msg.WarehouseLimit;
        FreightLimit = msg.FreightLimit;
        PrivateSellLimit = msg.PrivateSellLimit;
        PrivateBuyLimit = msg.PrivateBuyLimit;
        DwarfRecipeLimit = msg.DwarfRecipeLimit;
        CommonRecipeLimit = msg.CommonRecipeLimit;
        HasInventoryLimit = true;
    }

    public static void Reset()
    {
        InventoryLimit = 0;
        WarehouseLimit = 0;
        FreightLimit = 0;
        PrivateSellLimit = 0;
        PrivateBuyLimit = 0;
        DwarfRecipeLimit = 0;
        CommonRecipeLimit = 0;
        HasInventoryLimit = false;
    }
}