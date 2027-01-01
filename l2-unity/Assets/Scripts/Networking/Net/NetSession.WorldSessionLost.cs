using UnityEngine;

public sealed partial class NetSession : MonoBehaviour
{
    static string _pendingWorldSessionLostPlayerMessage;
    bool _worldSessionLossHandled;

    internal static string ConsumePendingWorldSessionLostPlayerMessage()
    {
        string line = _pendingWorldSessionLostPlayerMessage;
        _pendingWorldSessionLostPlayerMessage = null;
        return line;
    }

    internal void ResetWorldSessionLossHandlingForNewSession() => _worldSessionLossHandled = false;

    /// <summary>
    /// Single entry for an unexpected zone session end: clears in-world client state once,
    /// surfaces the disconnect reason, then raises <see cref="IZoneTransport.OnDisconnected"/>.
    /// </summary>
    internal void NotifyWorldSessionLost(string transportReason)
    {
        if (_worldSessionLossHandled)
            return;
        _worldSessionLossHandled = true;

        string playerLine = ZoneCloseReasonLines.ForPlayer(transportReason);
        _pendingWorldSessionLostPlayerMessage = playerLine;
        ConnectionHealth.LatchDisconnectBanner(playerLine);

        _helloZone = false;
        SessionObjectId = 0;

        ResetActiveWorldClientState();
        SystemMenuExitConfirm.Flow.OnSessionLost();

        LoginPacketServices.CharSelect?.ShowLobbyStatus(playerLine);

        ZoneCommands.Transport?.NotifyDisconnected();
    }
}