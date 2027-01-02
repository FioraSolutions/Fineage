using System.Collections.Generic;
using UnityEngine;
using static L2Slot;

/// <summary>Private-store browse commit (#3007) and manage buy/sell price entry.</summary>
public partial class DealerWindow
{
    const int SysstringPrivateShopTitle = 498;
    const int DialogIdPrivateStorePrice = 9333;
    const int DialogIdPrivateStoreSellPrice = 9334;
    const int SystemMsgSellPricePrompt = 322;
    const int SysstringBuyPricePrompt = 569;

    Product _pendingManageStoreSource;
    int _pendingManageStoreCount;
    int _pendingManageStorePosition;
    List<Product> _pendingManageStoreServerList;
    ProductType _pendingManageStoreProductType;

    static bool IsManageStoreSetup(ProductType productType) =>
        productType == ProductType.PrivateStoreManageBuy
        || productType == ProductType.PrivateStoreManageSell;

    /// <summary>Browse another player's sell store (buy from list).</summary>
    public void BeginPrivateStoreBuyBrowse(
        int storeObjectId,
        List<Product> goods,
        int buyerAdena,
        int packaged,
        string storeSellerName)
    {
        SetProductType(ProductType.PrivateStorePurchase);
        SetPrivateStoreMessage("");
        ApplyInterludeChrome(SysstringPrivateShopTitle);
        ApplyPrivateStoreWindowTitle(packaged > 0, storeSellerName ?? "");
        UpdateBuyData(goods, false, storeObjectId);
        double percent = _maxWeight > 0 ? (_currentDataWeight * 100.0) / _maxWeight : 0;
        UpdateDataForm(buyerAdena, percent, _currentDataWeight, _maxWeight);
    }

    void MaybePromptManageStorePrice(SlotType type, List<Product> listServer, int position, int selectCount)
    {
        if (!IsManageStoreSetup(_productType) || type != SlotType.PriceSell)
            return;

        if (!IsIndexValid(listServer, position))
            return;
        Product source = listServer[position];
        if (source == null)
        {
            Debug.LogError(
                "[PrivateStore] manage-store price prompt source=null position="
                + position
                + " productType="
                + _productType);
            return;
        }

        _pendingManageStoreSource = source;
        _pendingManageStoreCount = selectCount;
        _pendingManageStorePosition = position;
        _pendingManageStoreServerList = listServer;
        _pendingManageStoreProductType = _productType;

        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        int dialogId = _productType == ProductType.PrivateStoreManageSell
            ? DialogIdPrivateStoreSellPrice
            : DialogIdPrivateStorePrice;
        string message = ManageStorePricePrompt(_productType);
        bool shown = dialog.ShowNumberPad(
            dialogId,
            2_000_000_000,
            message,
            OnManageStorePriceChosen,
            OnManageStorePriceCanceled);
        if (!shown)
            Debug.LogError("[PrivateStore] manage-store price dialog refused (DialogBox in use).");
    }

    static string ManageStorePricePrompt(ProductType productType)
    {
        if (productType == ProductType.PrivateStoreManageSell)
        {
            string msg = InterludeSystemMsgFormat.Format(SystemMsgSellPricePrompt, "", "");
            if (!string.IsNullOrEmpty(msg) && !msg.StartsWith("[text ", System.StringComparison.Ordinal))
                return msg;
            return "Please decide on the sales price.";
        }

        return DealerWindow.TryGetSysstring(SysstringBuyPricePrompt, out string text)
            ? text
            : "Enter the purchase price.";
    }

    void OnManageStorePriceCanceled(int id)
    {
        _pendingManageStoreSource = null;
        _pendingManageStoreServerList = null;
    }

    void OnManageStorePriceChosen(int id, int price)
    {
        if (price <= 0)
        {
            Debug.LogError("[PrivateStore] manage-store price must be > 0 (got " + price + ")");
            return;
        }

        Product source = _pendingManageStoreSource;
        List<Product> listServer = _pendingManageStoreServerList;
        int position = _pendingManageStorePosition;
        int selectCount = _pendingManageStoreCount;
        ProductType productType = _pendingManageStoreProductType;
        _pendingManageStoreSource = null;
        _pendingManageStoreServerList = null;

        if (source == null || listServer == null)
        {
            Debug.LogError("[PrivateStore] manage-store price callback missing pending source.");
            return;
        }

        if (productType == ProductType.PrivateStoreManageSell && source.ObjId <= 0)
        {
            Debug.LogError(
                "[PrivateStore] manage-sell cart line itemId=" + source.ItemId + " missing inventoryObjectId");
        }

        Product cartLine = source.Clone();
        cartLine.SetCount(selectCount);
        cartLine.SetPrice(price);
        _tradeItemMover.MovingWithCopy(cartLine, listServer, position, GetShopTransferMode());
    }
}