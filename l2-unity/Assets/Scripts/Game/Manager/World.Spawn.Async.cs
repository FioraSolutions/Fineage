using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class World
{
    readonly HashSet<int> _pendingAsyncNpcSpawns = new HashSet<int>();
    readonly Dictionary<int, Coroutine> _asyncNpcSpawnCoroutines = new Dictionary<int, Coroutine>();

    public bool IsNpcSpawnPending(int objectId) => _pendingAsyncNpcSpawns.Contains(objectId);

    public void CancelPendingNpcSpawn(int objectId)
    {
        _pendingAsyncNpcSpawns.Remove(objectId);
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
        _npcModelStore?.Reset();
    }

    void SpawnNpcWithRequest(NpcSpawnRequest request)
    {
        if (request == null || request.Identity == null)
            return;

        if (request.Identity.EntityType == EntityType.NPC)
        {
            if (_npcSpawner != null)
                _npcSpawner.Spawn(request, this);
        }
        else if (_monsterSpawner != null)
        {
            _monsterSpawner.Spawn(request, this);
        }
    }

    IEnumerator SpawnNpcWhenModelReady(NpcSpawnRequest request)
    {
        int objectId = request.Identity.Id;
        try
        {
            string mesh = string.IsNullOrEmpty(request.ResolvedMesh)
                ? request.Npcgrp.Mesh
                : request.ResolvedMesh;
            if (_npcModelStore != null)
                yield return _npcModelStore.EnsureLoaded(mesh);

            if (!_pendingAsyncNpcSpawns.Remove(objectId))
                yield break;

            Entity live = GetEntityNoLockSync(objectId);
            if (live != null)
                yield break;

            if (request.Prefab == null)
                request.Prefab = _models != null ? _models.GetNpc(mesh) : null;
            if (request.Prefab == null)
                yield break;

            SpawnNpcWithRequest(request);
        }
        finally
        {
            _asyncNpcSpawnCoroutines.Remove(objectId);
        }
    }
}