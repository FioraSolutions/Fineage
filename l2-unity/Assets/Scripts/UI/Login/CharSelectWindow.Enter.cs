using System.Collections;
using UnityEngine;

public partial class CharSelectWindow
{
    public bool IsEnteringWorld => _enterWorld.IsEntering;

    public void NotifyEnterWorldSucceeded()
    {
        _enterWorld.Succeed();
    }

    public void NotifyEnterWorldFailed(string message)
    {
        if (!_enterWorld.IsEntering)
            return;
        _enterWorld.Fail();
        NetSession.TryGetBound()?.AbortZoneEnter();
        RefreshLobbyActions();
        string line = string.IsNullOrWhiteSpace(message)
            ? "Could not enter the world. Try again."
            : message.Trim();
        ShowLobbyStatus(line);
    }

    public void BeginNetworkEnterPhase()
    {
        StopEnterWorldTimeout();
    }

    void StopEnterWorldTimeout()
    {
        if (_enterTimeout == null)
            return;
        StopCoroutine(_enterTimeout);
        _enterTimeout = null;
    }
}
