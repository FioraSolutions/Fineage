using UnityEngine;
using UnityEngine.UIElements;

public partial class TradeWindow
{
    static bool _localeHookInstalled;
    Label _exchangeListHeaderLabel;

    void EnsureTradeLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForTradeWindow;
    }

    void OnLocaleChangedForTradeWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyTradeStaticLabels();
        ApplyButtonLabels();
        InterludeHudWindowTitleL10n.Apply(_windowEle, LayoutName);
    }

    public void ApplyTradeStaticLabels()
    {
        EnsureTradeLocaleHook();
        ApplyExchangeListHeader(_windowEle, ref _exchangeListHeaderLabel);
    }

    /// <summary>Paints TradeNameTextConst (sysstring 1435). Used at runtime and in EditMode tests.</summary>
    public static void ApplyExchangeListHeader(VisualElement tradeWndRoot, ref Label cachedLabel)
    {
        if (tradeWndRoot == null)
            return;

        if (cachedLabel == null)
            cachedLabel = tradeWndRoot.Q<Label>(TradeWindowCatalog.TradeNameTextConstControl);

        if (cachedLabel == null)
        {
            Debug.LogError(
                "[TradeWnd] missing label \""
                + TradeWindowCatalog.TradeNameTextConstControl
                + "\"; cannot paint sysstring "
                + TradeWindowCatalog.SysstringMyExchangeList
                + ".");
            return;
        }

        if (!TryGetSysstring(TradeWindowCatalog.SysstringMyExchangeList, out string text))
            return;
        cachedLabel.text = text;
    }

    public static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[TradeWnd] TablePacketServices.SysStrings is not loaded; sysstring "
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
                "[TradeWnd] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}