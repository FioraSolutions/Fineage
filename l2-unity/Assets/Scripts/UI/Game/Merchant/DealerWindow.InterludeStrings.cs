using UnityEngine;
using UnityEngine.UIElements;

public partial class DealerWindow
{
    static bool _localeHookInstalled;

    Label _priceConstLabel;
    Label _adenaConstLabel;
    int _titleSysstringId;
    int _warehouseFeePerLine;

    public int WarehouseFeePerLine => _warehouseFeePerLine;

    public void SetWarehouseFeePerLine(int feePerLine)
    {
        _warehouseFeePerLine = feePerLine > 0 ? feePerLine : 0;
    }

    void EnsureLocaleRefreshHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForDealer;
    }

    void OnLocaleChangedForDealer()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        if (IsManageStoreSetup(_productType))
        {
            ApplyPanelHeadersForProductType();
            ApplyConstLabelsForProductType();
            ApplyPrivateStoreManageChromeVisibility();
            return;
        }

        if (_titleSysstringId > 0)
            ApplyWindowTitleSysstring(_titleSysstringId);
        ApplyPanelHeadersForProductType();
        ApplyConstLabelsForProductType();
        ApplyOkCancelLabels();
    }

    public void ApplyInterludeChrome(int titleSysstringId)
    {
        EnsureLocaleRefreshHook();
        _titleSysstringId = titleSysstringId;
        ApplyWindowTitleSysstring(titleSysstringId);
        ApplyPanelHeadersForProductType();
        ApplyConstLabelsForProductType();
        ApplyOkCancelLabels();
    }

    void ApplyWindowTitleSysstring(int sysstringId)
    {
        if (!TryGetSysstring(sysstringId, out string title))
            return;
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    public void ApplyPanelHeadersForProductType()
    {
        (int topId, int bottomId) = PanelHeaderSysstrings(_productType);
        ApplyHeaderLabel(_panelSellHeaderName, topId, "TopText");
        ApplyHeaderLabel(_panelBuyHeaderName, bottomId, "BottomText");
    }

    void ApplyConstLabelsForProductType()
    {
        int priceLabelId = PriceConstSysstring(_productType);
        ApplyHeaderLabel(_priceConstLabel, priceLabelId, "PriceConstText");
        ApplyHeaderLabel(_adenaConstLabel, DealerWindowCatalog.SysstringAdenaLabel, "AdenaConstText");
    }

    static (int top, int bottom) PanelHeaderSysstrings(ProductType type)
    {
        return type switch
        {
            ProductType.BUY => (137, 139),
            ProductType.SELL => (138, 137),
            ProductType.PrivateStorePurchase => (137, 139),
            ProductType.PrivateStoreSellTo => (137, 502),
            ProductType.PrivateStoreManageBuy => (137, 139),
            ProductType.PrivateStoreManageSell => (503, 137),
            ProductType.WHDepositList => (138, 132),
            ProductType.WHWithdrawList => (132, 133),
            _ => (137, 139),
        };
    }

    static int PriceConstSysstring(ProductType type)
    {
        return type switch
        {
            ProductType.BUY => 142,
            ProductType.SELL or ProductType.PrivateStoreManageSell => 143,
            ProductType.WHDepositList or ProductType.WHWithdrawList => DealerWindowCatalog.SysstringFeeLabel,
            _ => 142,
        };
    }

    static void ApplyHeaderLabel(Label label, int sysstringId, string controlName)
    {
        if (label == null)
        {
            Debug.LogError(
                "[DealerWindow] missing label control \""
                + controlName
                + "\"; cannot paint sysstring "
                + sysstringId
                + ".");
            return;
        }

        if (!TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    void ApplyOkCancelLabels()
    {
        var ok = (Button)GetElementById("SuccessButton");
        var cancel = (Button)GetElementById("CloseButton");
        try
        {
            InterludeButtonLabel.Apply(ok, DealerWindowCatalog.SysstringButtonOk, "DealerWindow");
            InterludeButtonLabel.Apply(cancel, DealerWindowCatalog.SysstringButtonCancel, "DealerWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[DealerWindow] " + ex.Message);
        }
    }

    public static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[DealerWindow] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError(
                "[DealerWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}