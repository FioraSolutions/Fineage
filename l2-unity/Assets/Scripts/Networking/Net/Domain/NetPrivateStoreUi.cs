using System.Collections.Generic;
using UnityEngine;

/// <summary>Opens shop UI for browsing another player's private sell store (Refs #3007).</summary>
public static class NetPrivateStoreUi
{
    public static void OnSellListReceived(NetPrivateStoreSellList list)
    {
        if (list.StoreObjectId <= 0)
            return;

        DealerWindow dealer = MerchantPacketServices.Dealer;
        if (dealer == null)
        {
            Debug.LogError("[PrivateStore] DealerWindow is not bound; cannot open sell-list browse.");
            return;
        }

        List<Product> goods = ProductsFromSellList(list.Items);
        dealer.BeginPrivateStoreBuyBrowse(list.StoreObjectId, goods, (int)list.BuyerAdena);
        dealer.ShowWindowToCenter();
    }

    static List<Product> ProductsFromSellList(NetPrivateStoreSellRow[] items)
    {
        var products = new List<Product>();
        if (items == null)
            return products;

        for (int i = 0; i < items.Length; i++)
        {
            NetPrivateStoreSellRow row = items[i];
            int type2 = NetNpcWindows.Type2FromItemId(row.ItemId);
            int count = row.Count > int.MaxValue ? int.MaxValue : (int)row.Count;
            int price = row.Price > int.MaxValue ? int.MaxValue : (int)row.Price;
            products.Add(new Product(
                0,
                row.InventoryObjectId,
                count,
                type2,
                0,
                0,
                row.EnchantLevel,
                price,
                row.ItemId));
        }

        return products;
    }
}