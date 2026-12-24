using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Async, deduplicated NPC prefab loads keyed by npcgrp mesh name.</summary>
public sealed class NpcModelStore
{
    struct InflightEntry
    {
        public ResourceRequest Request;
        public int Generation;
    }

    readonly ModelTable _models;
    readonly Dictionary<string, InflightEntry> _inflight =
        new Dictionary<string, InflightEntry>(System.StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _misses =
        new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

    int _generation;

    public int StartedLoadCount { get; private set; }

    public NpcModelStore(ModelTable models)
    {
        _models = models;
    }

    public bool IsKnownMiss(string mesh) =>
        !string.IsNullOrEmpty(mesh) && _misses.Contains(mesh);

    public void Reset()
    {
        _generation++;
        _inflight.Clear();
        _misses.Clear();
        _models?.ClearNpcPrefabInstances();
        StartedLoadCount = 0;
    }

    public IEnumerator PreloadMeshes(IReadOnlyList<string> meshes)
    {
        if (meshes == null || meshes.Count == 0)
            yield break;
        for (int i = 0; i < meshes.Count; i++)
        {
            string mesh = meshes[i];
            if (!string.IsNullOrEmpty(mesh))
                yield return EnsureLoaded(mesh);
        }
    }

    public IEnumerator EnsureLoaded(string mesh)
    {
        if (string.IsNullOrEmpty(mesh) || _models == null)
            yield break;
        if (_misses.Contains(mesh))
            yield break;
        if (_models.TryGetLoadedNpcPrefab(mesh, out GameObject cached) && cached != null)
            yield break;

        if (_inflight.TryGetValue(mesh, out InflightEntry existing))
        {
            ResourceRequest request = existing.Request;
            while (request != null && !request.isDone)
                yield return null;
            TryCompleteLoad(mesh, request, existing.Generation);
            yield break;
        }

        if (!NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath))
        {
            _misses.Add(mesh);
            Debug.LogError(
                "[NpcModelStore] no index entry for mesh '" + mesh + "' ("
                + NpcPrefabIndex.RelativePath + ")");
            yield break;
        }

        if (resourcesPath.EndsWith("_npc", System.StringComparison.Ordinal))
        {
            GameObject syncPrefab = NpcPrefabResources.LoadGameObject(resourcesPath);
            if (syncPrefab != null)
            {
                _models.RegisterNpcPrefab(mesh, syncPrefab);
                yield break;
            }
        }

        int generation = _generation;
        ResourceRequest load = Resources.LoadAsync<GameObject>(resourcesPath);
        StartedLoadCount++;
        _inflight[mesh] = new InflightEntry { Request = load, Generation = generation };
        yield return load;
        TryCompleteLoad(mesh, load, generation);
    }

    void TryCompleteLoad(string mesh, ResourceRequest request, int generation)
    {
        if (generation != _generation || request == null || !request.isDone)
            return;
        if (_models.TryGetLoadedNpcPrefab(mesh, out GameObject already) && already != null)
        {
            if (_inflight.TryGetValue(mesh, out InflightEntry cur) && cur.Request == request)
                _inflight.Remove(mesh);
            return;
        }

        if (!_inflight.TryGetValue(mesh, out InflightEntry entry) || entry.Request != request)
            return;

        _inflight.Remove(mesh);

        GameObject prefab = null;
        if (NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath))
            prefab = NpcPrefabResources.LoadGameObject(resourcesPath);

        if (!NpcPrefabResources.LooksLikeNpcPrefab(prefab))
        {
            GameObject fromAsync = request.asset as GameObject;
            if (NpcPrefabResources.LooksLikeNpcPrefab(fromAsync))
                prefab = fromAsync;
        }

        if (prefab == null)
        {
            _misses.Add(mesh);
            Debug.LogError(
                "[NpcModelStore] load did not return an NPC prefab for mesh '"
                + mesh + "' path (see " + NpcPrefabIndex.RelativePath + ")");
            return;
        }

        _models.RegisterNpcPrefab(mesh, prefab);
    }
}