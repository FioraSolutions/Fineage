using System.Collections.Generic;
using UnityEngine;
using static L2Slot;

/// <summary>Private-store browse commit (#3007) and manage-buy price entry (#3008).</summary>
public partial class DealerWindow
{
    const int SysstringPrivateShopTitle = 498;
    const int DialogIdPrivateStorePrice = 9333;

    Product _pendingManageBuySource;
    int _pendingManageBuyCount;
    int _pendingManageBuyPosition;
    List<Product> _pendingManageBuyServerList;

    /// <summary>Browse another player's sell store (buy from list).</summary>
    public void BeginPrivateStoreBuyBrowse(int storeObjectId, List<Product> goods, int buyerAdena)
    {
        SetProductType(ProductType.PrivateStorePurchase);
        ApplyInterludeChrome(SysstringPrivateShopTitle);
        UpdateBuyData(goods, false, storeObjectId);
        double percent = _maxWeight > 0 ? (_currentDataWeight * 100.0) / _maxWeight : 0;
        UpdateDataForm(buyerAdena, percent, _currentDataWeight, _maxWeight);
    }

    void MaybePromptManageBuyPrice(SlotType type, List<Product> listServer, int position, int selectCount)
    {
        if (_productType != ProductType.PrivateStoreManageBuy || type != SlotType.PriceSell)
            return;

        if (!IsIndexValid(listServer, position))
            return;
        Product source = listServer[position];
        if (source == null)
        {
            Debug.LogError("[PrivateStore] manage-buy price prompt source=null position=" + position);
            return;
        }

        _pendingManageBuySource = source;
        _pendingManageBuyCount = selectCount;
        _pendingManageBuyPosition = position;
        _pendingManageBuyServerList = listServer;

        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        string message = DealerWindow.TryGetSysstring(569, out string text)
            ? text
            : "Enter the purchase price.";
        bool shown = dialog.ShowNumberPad(
            DialogIdPrivateStorePrice,
            2_000_000_000,
            message,
            OnManageBuyPriceChosen,
            OnManageBuyPriceCanceled);
        if (!shown)
            Debug.LogError("[PrivateStore] manage-buy price dialog refused (DialogBox in use).");
    }

    void OnManageBuyPriceCanceled(int id)
    {
        _pendingManageBuySource = null;
        _pendingManageBuyServerList = null;
    }

    void OnManageBuyPriceChosen(int id, int price)
    {
        if (price <= 0)
        {
            Debug.LogError("[PrivateStore] manage-buy price must be > 0 (got " + price + ")");
            return;
        }

        Product source = _pendingManageBuySource;
        List<Product> listServer = _pendingManageBuyServerList;
        int position = _pendingManageBuyPosition;
        int selectCount = _pendingManageBuyCount;
        _pendingManageBuySource = null;
        _pendingManageBuyServerList = null;

        if (source == null || listServer == null)
        {
            Debug.LogError("[PrivateStore] manage-buy price callback missing pending source.");
            return;
        }

        Product cartLine = source.Clone();
        cartLine.SetCount(selectCount);
        cartLine.SetPrice(price);
        _tradeItemMover.MovingWithCopy(cartLine, listServer, position, GetShopTransferMode());
    }
}