using UnityEngine.UIElements;

public partial class ServerSelectWindow
{
    bool _charSelectLocaleHookInstalled;

    void EnsureCharSelectLocaleHook()
    {
        if (_charSelectLocaleHookInstalled)
            return;
        _charSelectLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForCharSelectEntryLock;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForCharSelectEntryLock;
            _charSelectLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForCharSelectEntryLock()
    {
        if (!_charSelectEntryLock || _netStatusLabel == null)
            return;
        ShowNetStatusMessage(L10n.Get(LobbyCharSelectEntryPresentation.LoadingCharactersKey));
    }

    public void RefreshCharSelectEntryLockPresentation()
    {
        EnsureCharSelectLocaleHook();
        if (_charSelectEntryLock)
            ShowNetStatusMessage(L10n.Get(LobbyCharSelectEntryPresentation.LoadingCharactersKey));
    }
}