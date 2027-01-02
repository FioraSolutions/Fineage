using UnityEngine.UIElements;

public partial class ServerSelectWindow
{
    bool _charSelectEntryLock;

    public bool IsCharSelectEntryLocked => _charSelectEntryLock;

    public void SetCharSelectEntryLock(bool locked, string statusMessage = null)
    {
        _charSelectEntryLock = locked;
        SetNetConfirmEnabled(!locked && IsSelectedServerSelectableForNet());
        EnsureCharSelectLocaleHook();
        if (locked)
        {
            string message = string.IsNullOrEmpty(statusMessage)
                ? L10n.Get(LobbyCharSelectEntryPresentation.LoadingCharactersKey)
                : statusMessage;
            if (!string.IsNullOrEmpty(message))
                ShowNetStatusMessage(message);
        }
        else
        {
            ClearNetStatusMessage();
        }
    }

    public void ClearCharSelectEntryLock() => SetCharSelectEntryLock(false);
}