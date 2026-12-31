using UnityEngine.UIElements;

public partial class ServerSelectWindow
{
    bool _charSelectEntryLock;

    public bool IsCharSelectEntryLocked => _charSelectEntryLock;

    public void SetCharSelectEntryLock(bool locked, string statusMessage = null)
    {
        _charSelectEntryLock = locked;
        SetNetConfirmEnabled(!locked && IsSelectedServerSelectableForNet());
        if (locked)
        {
            if (!string.IsNullOrEmpty(statusMessage))
                ShowNetStatusMessage(statusMessage);
        }
        else
        {
            ClearNetStatusMessage();
        }
    }

    public void ClearCharSelectEntryLock() => SetCharSelectEntryLock(false);
}