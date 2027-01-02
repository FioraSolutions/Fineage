public partial class PartyInvitationWindow
{
    static bool _localeHookInstalled;

    void EnsurePartyInvitationLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForPartyInvitation;
    }

    void OnLocaleChangedForPartyInvitation()
    {
        if (string.IsNullOrEmpty(_inviterName))
            return;

        DialogBoxWindow dialog = DialogBoxPacketServices.Dialog;
        if (dialog == null || !dialog.IsShowing(DialogBoxIds.PartyInvitation))
            return;

        dialog.TryRefreshVisibleMessage(InterludeSystemMsgFormat.Format(SysMsgPartyInvitation, _inviterName));
    }

    public void RegisterPartyInvitationLocaleHook() => EnsurePartyInvitationLocaleHook();
}