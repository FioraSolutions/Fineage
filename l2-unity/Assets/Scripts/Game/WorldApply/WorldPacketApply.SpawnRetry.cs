using System.Collections.Generic;
using VContainer;

public sealed partial class WorldPacketApply
{
    readonly HashSet<int> _npcAsyncRetryQueued = new HashSet<int>();

    public void CompleteAsyncNpcSpawn(int objectId)
    {
        _spawnAttempts.Remove(objectId);
        _gameEvents?.Publish(new EntitySpawnedEvent(objectId));
    }

    public void CancelNpcSpawnRetry(int objectId)
    {
        _npcAsyncRetryQueued.Remove(objectId);
        _spawnAttempts.Remove(objectId);
        ClearExpectedSpawnState(objectId);
        ClearPendingNpcPackets(objectId);
    }

    public void CancelAllNpcSpawnRetries()
    {
        _npcAsyncRetryQueued.Clear();
        _spawnAttempts.Clear();
        ClearAllExpectedSpawnState();
        ClearAllPendingNpcPackets();
    }

    public void ScheduleNpcSpawnRetry(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null)
            return;

        int objectId = request.Identity.Id;

        string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
            ? request.Npcgrp?.Mesh
            : request.ResolvedMesh;
        if (!string.IsNullOrEmpty(mesh) && ResolveNpcModelStore()?.IsKnownMiss(mesh) == true)
        {
            ClearPendingNpcPackets(objectId);
            return;
        }

        _spawnAttempts.TryGetValue(objectId, out int attempts);
        attempts++;
        if (attempts > MaxSpawnAttempts)
        {
            _spawnAttempts.Remove(objectId);
            StorageNpc.getInstance().RemoveNpc(objectId);
            ClearExpectedSpawnState(objectId);
            ClearPendingNpcPackets(objectId);
            return;
        }

        _spawnAttempts[objectId] = attempts;

        if (_npcAsyncRetryQueued.Contains(objectId))
            return;

        _npcAsyncRetryQueued.Add(objectId);
        uint sessionGeneration = WorldSessionGeneration.Current;
        NpcInfoDto npcInfo = NpcInfoDto.FromKnownlist(
            request.Identity,
            request.Status,
            request.Stats,
            request.Appearance);
        QueueWorldNextFrame(apply =>
        {
            if (!_npcAsyncRetryQueued.Remove(objectId))
                return;
            if (SpawnFrameBudget.ShouldSuppressSpawn(objectId, sessionGeneration))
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