using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;
using Debug = UnityEngine.Debug;
using VContainer;

public partial class DealerWindow : L2PopupWindow
{
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Merchant/DealerWindow");
        _inventorySlotTemplate = LoadAsset(L2InventoryUiAssets.DealerItemSlot);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (_windowEle == null)
            return;

        _windowEle.AddToClassList(DealerWindowCatalog.NativeWindowClass);

        EnsureDealerBackTexture();

        VisualElement titleBar = InterludeWindowTitleChrome.EnsureTitleBar(
            _windowEle,
            string.Empty,
            absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(_windowEle);
        if (titleBar != null)
            titleBar.AddManipulator(new DragManipulator(titleBar, _windowEle));

        RegisterCloseWindowEventByName(InterludeWindowTitleChrome.CloseButtonName);
        RegisterClickWindowEvent(_windowEle, titleBar);

        _contentBuy = GetElementByClass("content-buy");
        _contentSell = GetElementByClass("content-sell");

        _price = (Label)GetElementById("PriceText");
        _adena = (Label)GetElementById("AdenaText");
        _currentWeight = (Label)GetElementById("InvenWeight__text");

        BindDealerScrollViews();

        _panelSellHeaderName = (Label)GetElementById("TopText");
        _panelBuyHeaderName = (Label)GetElementById("BottomText");
        _priceConstLabel = (Label)GetElementById("PriceConstText");
        _adenaConstLabel = (Label)GetElementById("AdenaConstText");

        Button successBtn = (Button)GetElementById("SuccessButton");
        successBtn.RegisterCallback<ClickEvent>(_ => HandleSuccessButtonClick());
        RegisterCloseWindowEventByName("CloseButton");

        Button upBtn = (Button)GetElementById("UpButton");
        Button downBtn = (Button)GetElementById("DownButton");
        if (upBtn != null)
            upBtn.RegisterCallback<ClickEvent>(_ => HandleDealerUpButton());
        if (downBtn != null)
            downBtn.RegisterCallback<ClickEvent>(_ => HandleDealerDownButton());

        _weiBar = GetElementById("InvenWeight__track");
        _weiBarBg = GetElementById("InvenWeight__fill");
        OnCenterScreen(root);
        CreateInitBuy();
        _productType = ProductType.NONE;
        EnsureLocaleRefreshHook();
        BindPrivateStoreManageChrome(root);
    }

    void BindDealerScrollViews()
    {
        ScrollView top = _windowEle?.Q<ScrollView>("TopScroll");
        ScrollView bottom = _windowEle?.Q<ScrollView>("BottomScroll");
        if (top != null)
            L2InterludeScrollView.ApplyRightColumn(top);
        if (bottom != null)
            L2InterludeScrollView.ApplyRightColumn(bottom);
    }

    void EnsureDealerBackTexture()
    {
        if (Resources.Load<Texture2D>(DealerWindowCatalog.BackTextureResource) == null)
        {
            Debug.LogError(
                "[DealerWindow] missing UI texture resource=\""
                + DealerWindowCatalog.BackTextureResource
                + "\" (retail L2UI_CH3.StoreWnd.Store1_back per docs/ui-original/ShopWnd.json).");
        }
    }

    public void SetProductType(ProductType type)
    {
        _productType = type;
        ApplyPanelHeadersForProductType();
        ApplyConstLabelsForProductType();
        ApplyPrivateStoreManageChromeVisibility();
    }
}
