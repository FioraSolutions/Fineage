using Fineage.Net.Contract;
using UnityEngine;

public sealed partial class NetSession
{
    void OnEntitySpawnRejected(EntitySpawnMsg spawn, string reason)
    {
        if (spawn == null)
            return;

        InvalidateEntitySpawnPending((ulong)spawn.EntityValue);

        if (spawn.Kind == EntityKindNet.Player && spawn.IsSelf)
            RejectSelfEntitySpawn(reason);
    }

    void InvalidateEntitySpawnPending(ulong entityValue)
    {
        if (entityValue == 0)
            return;
        _mainThread.InvalidateEntityPendingCoalesce(entityValue);
    }

    void RejectSelfEntitySpawn(string reason)
    {
        string line = string.IsNullOrWhiteSpace(reason)
            ? "Could not enter the world: invalid character data from the server."
            : "Could not enter the world: " + reason.Trim();
        CharSelectEnterWorld.Failed(line);
        DisconnectSession("entity-spawn-invalid");
        IGameManager manager = NetGameHost.TryGet() ?? GamePacketServices.Manager;
        manager?.OnRelogin();
    }
}