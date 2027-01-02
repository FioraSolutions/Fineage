using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>Maps dealer cart lines to Mobius private-store TX row shapes.</summary>
public static class PrivateStoreCartRows
{
    public static PrivateStoreSellRowNet[] ToPurchaseRows(IReadOnlyList<Product> cart)
    {
        if (cart == null || cart.Count == 0)
            return System.Array.Empty<PrivateStoreSellRowNet>();

        var rows = new PrivateStoreSellRowNet[cart.Count];
        for (int i = 0; i < cart.Count; i++)
        {
            Product line = cart[i];
            if (line == null)
            {
                Debug.LogError("[PrivateStore] ToPurchaseRows cart line " + i + " is null");
                continue;
            }

            if (line.ObjId <= 0)
            {
                Debug.LogError(
                    "[PrivateStore] ToPurchaseRows itemId=" + line.ItemId + " missing store inventoryObjectId");
            }

            rows[i] = new PrivateStoreSellRowNet
            {
                InventoryObjectId = line.ObjId,
                ItemId = line.ItemId,
                Count = line.Count,
                Price = line.Price,
                EnchantLevel = line.EnchantLevel
            };
        }

        return rows;
    }

    public static PrivateStoreSellRowNet[] ToSellToRows(IReadOnlyList<Product> cart) =>
        ToPurchaseRows(cart);

    public static PrivateStoreSellRowNet[] ToManageSellRows(IReadOnlyList<Product> cart) =>
        ToPurchaseRows(cart);

    public static PrivateStoreBuyRowNet[] ToManageBuyRows(IReadOnlyList<Product> cart)
    {
        if (cart == null || cart.Count == 0)
            return System.Array.Empty<PrivateStoreBuyRowNet>();

        var rows = new PrivateStoreBuyRowNet[cart.Count];
        for (int i = 0; i < cart.Count; i++)
        {
            Product line = cart[i];
            if (line == null)
            {
                Debug.LogError("[PrivateStore] ToManageBuyRows cart line " + i + " is null");
                continue;
            }

            if (line.ItemId <= 0)
            {
                Debug.LogError("[PrivateStore] ToManageBuyRows line " + i + " has itemId=" + line.ItemId);
            }

            if (line.Price < 0)
            {
                Debug.LogError(
                    "[PrivateStore] ToManageBuyRows itemId=" + line.ItemId + " has invalid price=" + line.Price);
            }

            rows[i] = new PrivateStoreBuyRowNet
            {
                ItemId = line.ItemId,
                Count = line.Count,
                Price = line.Price
            };
        }

        return rows;
    }
}