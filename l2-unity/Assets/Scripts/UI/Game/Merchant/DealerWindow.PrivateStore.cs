using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

public partial class DealerWindow
{
    int _privateStoreBuyObjectId;

    /// <summary>Browse another player's sell store (buy from list).</summary>
    public void BeginPrivateStoreBuyBrowse(int storeObjectId, List<Product> goods, int buyerAdena)
    {
        _privateStoreBuyObjectId = storeObjectId;
        SetProductType(ProductType.BUY);
        ApplyInterludeChrome(DealerWindowCatalog.SysstringShopTitle);
        UpdateBuyData(goods, false, storeObjectId);
        double percent = _maxWeight > 0 ? (_currentDataWeight * 100.0) / _maxWeight : 0;
        UpdateDataForm(buyerAdena, percent, _currentDataWeight, _maxWeight);
    }

    public override void HideWindow()
    {
        _privateStoreBuyObjectId = 0;
        base.HideWindow();
    }

    bool TryCommitPrivateStoreBuyCart(List<Product> cart)
    {
        if (_privateStoreBuyObjectId <= 0)
            return false;

        if (cart == null || cart.Count == 0)
        {
            Debug.LogWarning("[PrivateStore] buy confirm with empty cart storeObjectId=" + _privateStoreBuyObjectId);
            _privateStoreBuyObjectId = 0;
            return true;
        }

        SendServer(new RequestPrivateStoreBuyCommand(_privateStoreBuyObjectId, PrivateStoreRowsFromCart(cart)));
        _privateStoreBuyObjectId = 0;
        return true;
    }

    static PrivateStoreSellRowNet[] PrivateStoreRowsFromCart(List<Product> cart)
    {
        var rows = new PrivateStoreSellRowNet[cart.Count];
        for (int i = 0; i < cart.Count; i++)
        {
            Product line = cart[i];
            rows[i] = new PrivateStoreSellRowNet
            {
                InventoryObjectId = line.ObjId,
                ItemId = line.ItemId,
                Count = line.Count,
                Price = line.Price,
            };
        }

        return rows;
    }
}