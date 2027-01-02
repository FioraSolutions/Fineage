using System;
using UnityEngine;

/// <summary>Opens <see cref="DealerWindow"/> for private-store purchase / sell-to / manage-buy flows.</summary>
public static class NetPrivateStoreUi
{
    const int SysstringPrivateShopTitle = 498;

    public static void OpenSellStoreBrowse(NetPrivateStoreSellList list)
    {
        DealerWindow dealer = MerchantPacketServices.Dealer;
        if (dealer == null)
        {
            FineageLog.Error(FineageLogCategory.Net, "PrivateStoreListSell: DealerWindow is not bound.");
            return;
        }

        var products = NetPrivateStoreProducts.FromSellList(list);
        if (products.Count == 0)
        {
            FineageLog.Warn(
                FineageLogCategory.Net,
                "PrivateStoreListSell storeObjectId=" + list.StoreObjectId + " has no buyable rows.");
        }

        try
        {
            dealer.SetPrivateStoreMessage(list.Message);
            dealer.SetProductType(ProductType.PrivateStorePurchase);
            dealer.ApplyInterludeChrome(SysstringPrivateShopTitle);
            dealer.UpdateBuyData(products, false, list.StoreObjectId);
            dealer.UpdateDataForm((int)Math.Min(list.BuyerAdena, int.MaxValue), 0, 0, 0);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] sell browse window: " + ex.Message);
        }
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
            dealer.SetProductType(ProductType.PrivateStoreManageBuy);
            dealer.ApplyInterludeChrome(SysstringPrivateShopTitle);
            dealer.UpdateBuyData(bag, true, 0);
            dealer.UpdateDataForm(0, 0, 0, 0);
            dealer.ShowWindowToCenter();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PrivateStore] manage buy window: " + ex.Message);
        }
    }
}