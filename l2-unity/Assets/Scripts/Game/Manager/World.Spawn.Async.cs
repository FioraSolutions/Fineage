using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class World
{
    readonly HashSet<int> _pendingAsyncNpcSpawns = new HashSet<int>();
    readonly Dictionary<int, Coroutine> _asyncNpcSpawnCoroutines = new Dictionary<int, Coroutine>();
    readonly Dictionary<int, NpcSpawnRequest> _latestPendingNpcRequests = new Dictionary<int, NpcSpawnRequest>();

    public bool IsNpcSpawnPending(int objectId) => _pendingAsyncNpcSpawns.Contains(objectId);

    public void CancelPendingNpcSpawn(int objectId)
    {
        _pendingAsyncNpcSpawns.Remove(objectId);
        _latestPendingNpcRequests.Remove(objectId);
        if (_asyncNpcSpawnCoroutines.TryGetValue(objectId, out Coroutine running))
        {
            if (running != null)
                StopCoroutine(running);
            _asyncNpcSpawnCoroutines.Remove(objectId);
        }
    }

    public void CancelPendingNpcSpawns()
    {
        foreach (KeyValuePair<int, Coroutine> pair in _asyncNpcSpawnCoroutines)
        {
            if (pair.Value != null)
                StopCoroutine(pair.Value);
        }

        _asyncNpcSpawnCoroutines.Clear();
        _pendingAsyncNpcSpawns.Clear();
        _latestPendingNpcRequests.Clear();
        _npcModelStore?.Reset();
    }

    bool SpawnNpcWithRequest(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null)
            return false;

        if (request.Identity.EntityType == EntityType.NPC)
        {
            if (_npcSpawner == null)
                return false;
            return _npcSpawner.Spawn(request, this) != null;
        }

        if (_monsterSpawner == null)
            return false;
        return _monsterSpawner.Spawn(request, this) != null;
    }

    void QueuePendingNpcSpawn(NpcSpawnRequest request)
    {
        int objectId = request.Identity.Id;
        _latestPendingNpcRequests[objectId] = request;
        _pendingAsyncNpcSpawns.Add(objectId);

        if (_asyncNpcSpawnCoroutines.ContainsKey(objectId))
            return;

        Coroutine handle = null;
        handle = StartCoroutine(SpawnNpcWhenModelReady(objectId, () => handle));
        _asyncNpcSpawnCoroutines[objectId] = handle;
    }

    IEnumerator SpawnNpcWhenModelReady(int objectId, System.Func<Coroutine> runningHandle)
    {
        try
        {
            while (_latestPendingNpcRequests.TryGetValue(objectId, out NpcSpawnRequest request))
            {
                string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
                    ? request.Npcgrp.Mesh
                    : request.ResolvedMesh;
                if (_npcModelStore != null)
                    yield return _npcModelStore.EnsureLoaded(mesh);

                if (!_latestPendingNpcRequests.TryGetValue(objectId, out request))
                    yield break;

                request.Prefab = _models != null ? _models.GetNpc(mesh) : null;
                EntitySpawnShared.FinalizeSpawnEntityTypeFromLoadedPrefab(request);

                if (request.Prefab == null)
                {
                    ClearPendingNpcSpawnState(objectId);
                    yield break;
                }

                Entity live = GetEntityNoLockSync(objectId);
                if (live != null)
                {
                    ClearPendingNpcSpawnState(objectId);
                    yield break;
                }

                if (!SpawnNpcWithRequest(request))
                {
                    ClearPendingNpcSpawnState(objectId);
                    yield break;
                }

                if (GetEntityNoLockSync(objectId) != null)
                {
                    ClearPendingNpcSpawnState(objectId);
                    yield break;
                }

                ClearPendingNpcSpawnState(objectId);
                yield break;
            }
        }
        finally
        {
            Coroutine self = runningHandle != null ? runningHandle() : null;
            if (self != null
                && _asyncNpcSpawnCoroutines.TryGetValue(objectId, out Coroutine current)
                && current == self)
            {
                _asyncNpcSpawnCoroutines.Remove(objectId);
            }
        }
    }

    void ClearPendingNpcSpawnState(int objectId)
    {
        _pendingAsyncNpcSpawns.Remove(objectId);
        _latestPendingNpcRequests.Remove(objectId);
    }
}