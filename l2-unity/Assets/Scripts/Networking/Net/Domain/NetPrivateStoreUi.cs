using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Opens <see cref="DealerWindow"/> for private-store purchase / sell-to / manage-buy flows.</summary>
public static class NetPrivateStoreUi
{
    const int SysstringPrivateShopTitle = 498;

    /// <summary>Browse another player's sell store (Refs #3007 quantity + #3008 purchase).</summary>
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
        if (goods.Count == 0)
        {
            FineageLog.Warn(
                FineageLogCategory.Net,
                "PrivateStoreListSell storeObjectId=" + list.StoreObjectId + " has no buyable rows.");
        }

        try
        {
            dealer.SetPrivateStoreMessage(list.Message);
            dealer.BeginPrivateStoreBuyBrowse(
                list.StoreObjectId,
                goods,
                (int)Math.Min(list.BuyerAdena, int.MaxValue),
                list.Packaged,
                list.StoreName);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] sell browse window: " + ex.Message);
        }
    }

    /// <summary>Used by #3007 EditMode reflection; delegates to <see cref="NetPrivateStoreProducts"/>.</summary>
    static List<Product> ProductsFromSellList(NetPrivateStoreSellRow[] items)
    {
        var list = new NetPrivateStoreSellList { StoreObjectId = 0, Items = items ?? Array.Empty<NetPrivateStoreSellRow>() };
        return NetPrivateStoreProducts.FromSellList(list);
    }

    public static void OpenBuyStoreBrowse(NetPrivateStoreBuyList list)
    {
        DealerWindow dealer = MerchantPacketServices.Dealer;
        if (dealer == null)
        {
            FineageLog.Error(FineageLogCategory.Net, "PrivateStoreListBuy: DealerWindow is not bound.");
            return;
        }

        var bag = NetPrivateStoreProducts.FromLocalInventory();
        if (bag.Count == 0)
        {
            FineageLog.Warn(
                FineageLogCategory.Net,
                "PrivateStoreListBuy: inventory has no rows to sell into storeObjectId=" + list.StoreObjectId);
        }

        try
        {
            dealer.SetPrivateStoreMessage(list.Message);
            dealer.SetProductType(ProductType.PrivateStoreSellTo);
            dealer.ApplyInterludeChrome(SysstringPrivateShopTitle);
            dealer.ApplyPrivateStoreWindowTitle(false, list.StoreName);
            dealer.UpdateBuyData(bag, true, list.StoreObjectId);
            dealer.UpdateDataForm((int)Math.Min(list.StoreAdena, int.MaxValue), 0, 0, 0);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] buy browse window: " + ex.Message);
        }
    }

    public static void OpenManageBuyStore()
    {
        DealerWindow dealer = MerchantPacketServices.Dealer;
        if (dealer == null)
        {
            FineageLog.Error(FineageLogCategory.GameNet, "PrivateStoreManageBuy: DealerWindow is not bound.");
            return;
        }

        var bag = NetPrivateStoreProducts.FromLocalInventory();
        try
        {
            dealer.SetPrivateStoreMessage("");
            dealer.SetPrivateStorePackaged(0);
            dealer.SetProductType(ProductType.PrivateStoreManageBuy);
            dealer.ApplyInterludeChrome(SysstringPrivateShopTitle);
            dealer.ApplyPrivateStoreWindowTitle(false, null);
            dealer.UpdateBuyData(bag, true, 0);
            dealer.UpdateDataForm(0, 0, 0, 0);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] manage buy window: " + ex.Message);
        }
    }

    public static void OpenManageSellStore()
    {
        DealerWindow dealer = MerchantPacketServices.Dealer;
        if (dealer == null)
        {
            FineageLog.Error(FineageLogCategory.GameNet, "PrivateStoreManageSell: DealerWindow is not bound.");
            return;
        }

        var bag = NetPrivateStoreProducts.FromLocalInventory();
        try
        {
            dealer.SetPrivateStoreMessage("");
            dealer.SetPrivateStorePackaged(0);
            dealer.SetProductType(ProductType.PrivateStoreManageSell);
            dealer.ApplyInterludeChrome(SysstringPrivateShopTitle);
            dealer.ApplyPrivateStoreWindowTitle(false, null);
            dealer.UpdateBuyData(bag, true, 0);
            dealer.UpdateDataForm(0, 0, 0, 0);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] manage sell window: " + ex.Message);
        }
    }
}