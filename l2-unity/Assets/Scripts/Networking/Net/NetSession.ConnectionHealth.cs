using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    void TickConnectionHealth()
    {
        NetTransport zone = _zone;
        bool inWorld = zone != null && SessionObjectId != 0;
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
    }
}
