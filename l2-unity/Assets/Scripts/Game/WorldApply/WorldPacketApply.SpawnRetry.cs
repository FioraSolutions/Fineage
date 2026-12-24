using System.Collections.Generic;

public sealed partial class WorldPacketApply
{
    readonly HashSet<int> _npcAsyncRetryQueued = new HashSet<int>();
    readonly HashSet<int> _npcSpawnRetryCancelled = new HashSet<int>();

    public void CancelNpcSpawnRetry(int objectId)
    {
        _npcSpawnRetryCancelled.Add(objectId);
        _npcAsyncRetryQueued.Remove(objectId);
        _spawnAttempts.Remove(objectId);
    }

    public void CancelAllNpcSpawnRetries()
    {
        _npcSpawnRetryCancelled.Clear();
        _npcAsyncRetryQueued.Clear();
        _spawnAttempts.Clear();
    }

    public void ScheduleNpcSpawnRetry(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null)
            return;

        int objectId = request.Identity.Id;
        if (_npcSpawnRetryCancelled.Contains(objectId))
            return;

        string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
            ? request.Npcgrp?.Mesh
            : request.ResolvedMesh;
        if (!string.IsNullOrEmpty(mesh) && ResolveNpcModelStore()?.IsKnownMiss(mesh) == true)
            return;

        _spawnAttempts.TryGetValue(objectId, out int attempts);
        attempts++;
        if (attempts > MaxSpawnAttempts)
        {
            _spawnAttempts.Remove(objectId);
            StorageNpc.getInstance().RemoveNpc(objectId);
            return;
        }

        _spawnAttempts[objectId] = attempts;

        if (_npcAsyncRetryQueued.Contains(objectId))
            return;

        _npcAsyncRetryQueued.Add(objectId);
        var npcInfo = new NpcInfoDto
        {
            Identity = request.Identity,
            Status = request.Status,
            Stats = request.Stats
        };
        QueueWorldNextFrame(apply =>
        {
            _npcAsyncRetryQueued.Remove(objectId);
            if (_npcSpawnRetryCancelled.Contains(objectId))
                return;
            apply.UpdateNpc(npcInfo);
        });
    }

    static NpcModelStore ResolveNpcModelStore()
    {
        if (App.GameContainer == null)
            return null;
        try
        {
            return App.GameContainer.Resolve<NpcModelStore>();
        }
        catch
        {
            return null;
        }
    }
}