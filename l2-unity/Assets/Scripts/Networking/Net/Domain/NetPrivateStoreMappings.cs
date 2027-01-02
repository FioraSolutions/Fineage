using Fineage.Net.Contract;

/// <summary>Maps <see cref="Fineage.Net.Contract"/> private-store packets to client DTOs.</summary>
public static class NetPrivateStoreMappings
{
    public static NetPrivateStoreSellList ToSellList(PrivateStoreListSellNetMsg msg)
    {
        if (msg == null)
            return default;

        PrivateStoreSellRowNet[] items = msg.Items ?? System.Array.Empty<PrivateStoreSellRowNet>();
        var rows = new NetPrivateStoreSellRow[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            PrivateStoreSellRowNet row = items[i];
            if (row == null)
                continue;
            rows[i] = new NetPrivateStoreSellRow
            {
                InventoryObjectId = row.InventoryObjectId,
                ItemId = row.ItemId,
                Count = row.Count,
                Price = row.Price,
                EnchantLevel = row.EnchantLevel
            };
        }

        return new NetPrivateStoreSellList
        {
            StoreObjectId = msg.StoreObjectId,
            StoreName = msg.StoreName ?? "",
            Message = msg.Message ?? "",
            Packaged = msg.Packaged,
            BuyerAdena = msg.BuyerAdena,
            Items = rows
        };
    }

    public static NetPrivateStoreBuyList ToBuyList(PrivateStoreListBuyNetMsg msg)
    {
        if (msg == null)
            return default;

        PrivateStoreBuyRowNet[] items = msg.Items ?? System.Array.Empty<PrivateStoreBuyRowNet>();
        var rows = new NetPrivateStoreBuyRow[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            PrivateStoreBuyRowNet row = items[i];
            if (row == null)
                continue;
            rows[i] = new NetPrivateStoreBuyRow
            {
                ItemId = row.ItemId,
                Count = row.Count,
                Price = row.Price
            };
        }

        return new NetPrivateStoreBuyList
        {
            StoreObjectId = msg.StoreObjectId,
            StoreName = msg.StoreName ?? "",
            Message = msg.Message ?? "",
            StoreAdena = msg.StoreAdena,
            Items = rows
        };
    }
}