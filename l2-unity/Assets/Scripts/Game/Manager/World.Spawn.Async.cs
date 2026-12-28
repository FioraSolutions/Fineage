using System;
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

        _worldApply?.CancelNpcSpawnRetry(objectId);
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
        _worldApply?.CancelAllNpcSpawnRetries();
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

        Coroutine handle = StartCoroutine(SpawnNpcWhenModelReady(objectId));
        if (_pendingAsyncNpcSpawns.Contains(objectId))
            _asyncNpcSpawnCoroutines[objectId] = handle;
    }

    IEnumerator SpawnNpcWhenModelReady(int objectId)
    {
        uint sessionGeneration = WorldSessionGeneration.Current;
        try
        {
            string loadedMeshKey = null;
            while (_latestPendingNpcRequests.TryGetValue(objectId, out NpcSpawnRequest request))
            {
                if (!WorldSessionGeneration.Matches(sessionGeneration))
                    yield break;
                string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
                    ? request.Npcgrp.Mesh
                    : request.ResolvedMesh;

                if (!string.Equals(mesh, loadedMeshKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (_npcModelStore != null)
                        yield return _npcModelStore.EnsureLoaded(mesh);
                    loadedMeshKey = mesh;
                }

                if (!_latestPendingNpcRequests.TryGetValue(objectId, out request))
                    yield break;

                mesh = string.IsNullOrEmpty(request.ResolvedMesh)
                    ? request.Npcgrp.Mesh
                    : request.ResolvedMesh;

                if (!string.Equals(mesh, loadedMeshKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                request.Prefab = _models != null ? _models.GetNpc(mesh) : null;
                EntitySpawnShared.FinalizeSpawnEntityTypeFromLoadedPrefab(request);

                if (request.Prefab == null)
                {
                    ReportAsyncNpcSpawnFailure(request, "model load produced no prefab for mesh '" + mesh + "'");
                    yield break;
                }

                if (GetEntityNoLockSync(objectId) != null)
                    yield break;

                if (!WorldSessionGeneration.Matches(sessionGeneration))
                    yield break;

                if (!SpawnNpcWithRequest(request))
                {
                    ReportAsyncNpcSpawnFailure(request, "spawner returned no entity (spawner missing or invalid prefab)");
                    yield break;
                }

                if (GetEntityNoLockSync(objectId) != null)
                    _worldApply?.CompleteAsyncNpcSpawn(objectId);

                yield break;
            }
        }
        finally
        {
            if (WorldSessionGeneration.Matches(sessionGeneration))
            {
                _asyncNpcSpawnCoroutines.Remove(objectId);
                _pendingAsyncNpcSpawns.Remove(objectId);
                _latestPendingNpcRequests.Remove(objectId);
            }
        }
    }

    void ReportAsyncNpcSpawnFailure(NpcSpawnRequest request, string reason)
    {
        if (request?.Identity == null)
            return;

        Debug.LogError(
            "[World] async NPC spawn failed objectId="
            + request.Identity.Id
            + " npcId="
            + request.Identity.NpcId
            + ": "
            + reason);

        if (_npcModelStore != null && request != null)
        {
            string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
                ? request.Npcgrp?.Mesh
                : request.ResolvedMesh;
            if (!string.IsNullOrEmpty(mesh) && _npcModelStore.IsKnownMiss(mesh))
            {
                _worldApply?.ClearExpectedSpawnState(request.Identity.Id);
                _worldApply?.ClearPendingNpcPackets(request.Identity.Id);
                return;
            }
        }

        // Budget was consumed when the async load was first queued; a failed load must not
        // count as a second spawn start on the wire retry.
        SpawnFrameBudget.RefundSpawnStart();
        _worldApply?.ScheduleNpcSpawnRetry(request);
    }
}