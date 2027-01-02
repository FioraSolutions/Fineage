public partial class TradeRequestWindow
{
    static bool _localeHookInstalled;

    void EnsureTradeRequestLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForTradeRequest;
    }

    void OnLocaleChangedForTradeRequest()
    {
        if (string.IsNullOrEmpty(_requesterName))
            return;

        DialogBoxWindow dialog = DialogBoxPacketServices.Dialog;
        if (dialog == null || !dialog.IsShowing(DialogBoxIds.TradeRequest))
            return;

        dialog.TryRefreshVisibleMessage(InterludeSystemMsgFormat.Format(SysMsgTradeRequest, _requesterName));
    }

    public void RegisterTradeRequestLocaleHook() => EnsureTradeRequestLocaleHook();
}