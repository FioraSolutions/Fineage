using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Async, deduplicated NPC prefab loads keyed by npcgrp mesh name.</summary>
public sealed class NpcModelStore
{
    readonly ModelTable _models;
    readonly Dictionary<string, ResourceRequest> _inflight =
        new Dictionary<string, ResourceRequest>(System.StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _misses =
        new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

    MonoBehaviour _coroutineHost;

    public NpcModelStore(ModelTable models)
    {
        _models = models;
    }

    public void BindCoroutineHost(MonoBehaviour host) => _coroutineHost = host;

    public bool IsKnownMiss(string mesh) => !string.IsNullOrEmpty(mesh) && _misses.Contains(mesh);

    public void Reset()
    {
        _inflight.Clear();
        _misses.Clear();
        _models?.ClearNpcPrefabInstances();
    }

    public IEnumerator PreloadMeshes(IReadOnlyList<string> meshes)
    {
        if (meshes == null || meshes.Count == 0)
            yield break;
        for (int i = 0; i < meshes.Count; i++)
        {
            string mesh = meshes[i];
            if (string.IsNullOrEmpty(mesh))
                continue;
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

        if (_inflight.TryGetValue(mesh, out ResourceRequest existing))
        {
            while (existing != null && !existing.isDone)
                yield return null;
            yield break;
        }

        if (!NpcPrefabIndex.TryGetResourcesPath(mesh, out string resourcesPath))
        {
            _misses.Add(mesh);
            Debug.LogError(
                "[NpcModelStore] no index entry for mesh '" + mesh + "' (" + NpcPrefabIndex.RelativePath + ")");
            yield break;
        }

        ResourceRequest request = Resources.LoadAsync<GameObject>(resourcesPath);
        _inflight[mesh] = request;
        yield return request;
        _inflight.Remove(mesh);

        GameObject prefab = request.asset as GameObject;
        if (prefab == null)
        {
            _misses.Add(mesh);
            Debug.LogError(
                "[NpcModelStore] Resources.LoadAsync returned null for mesh '"
                + mesh + "' path '" + resourcesPath + "'");
            yield break;
        }

        _models.RegisterNpcPrefab(mesh, prefab);
    }

    public void Request(string mesh, System.Action<GameObject> onComplete)
    {
        if (onComplete == null)
            return;
        if (_models != null && _models.TryGetLoadedNpcPrefab(mesh, out GameObject loaded) && loaded != null)
        {
            onComplete(loaded);
            return;
        }

        if (_coroutineHost == null)
        {
            Debug.LogError("[NpcModelStore] coroutine host not bound — cannot async load mesh '" + mesh + "'");
            onComplete(null);
            return;
        }

        _coroutineHost.StartCoroutine(RequestRoutine(mesh, onComplete));
    }

    IEnumerator RequestRoutine(string mesh, System.Action<GameObject> onComplete)
    {
        yield return EnsureLoaded(mesh);
        GameObject prefab = null;
        if (_models != null)
            _models.TryGetLoadedNpcPrefab(mesh, out prefab);
        onComplete(prefab);
    }
}