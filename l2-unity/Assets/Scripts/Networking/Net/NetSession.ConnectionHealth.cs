using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    bool _healthTimeoutCloseDone;

    void TickConnectionHealth()
    {
        NetTransport zone = _zone;
        bool inWorld = zone != null && (SessionObjectId != 0 || ZoneLobbyActive);
        bool loading = AppFlow.IsWorldEntryInProgress;
        if (!loading)
        {
            TeleportTransitionController teleport = TeleportTransitionController.Instance;
            loading = teleport != null && teleport.Session != null && teleport.Session.Active;
        }

        ConnectionHealth.Tick(zone, inWorld, loading, (nonce, clientTimestamp) =>
        {
            NetTransport target = _zone;
            if (target == null)
                return System.Threading.Tasks.Task.CompletedTask;
            return target.SendAsync(
                NetOpcode.Ping,
                NetCodec.EncodePing(new PingMsg { Nonce = nonce, ClientTimestamp = clientTimestamp }),
                NextSeq());
        });

        // 15 s without a Pong: close the zone once through the same session-lost flow as a remote close.
        if (zone != null && !_healthTimeoutCloseDone && ConnectionHealth.TimedOut)
        {
            _healthTimeoutCloseDone = true;
            Debug.LogWarning("[ConnHealth] no Pong for " + ConnectionHealthMonitor.DisconnectedAfterSeconds + " s — closing the zone connection");
            HandleZoneClosed(zone, "health-timeout");
        }
    }

    internal void ResetHealthTimeoutCloseForSession()
    {
        _healthTimeoutCloseDone = false;
    }
}
