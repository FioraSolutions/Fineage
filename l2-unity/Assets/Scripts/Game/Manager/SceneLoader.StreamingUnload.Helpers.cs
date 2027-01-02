using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    /// <summary>
    /// The one runtime bind for a baked tile part (two-sided materials, StaticMesh sway, StaticMesh billboards).
    /// Streamed tiles and the additive l2_lobby scene both go through it.
    /// </summary>
    static void BindMapTilePart(string tile, string part, GameObject go)
    {
        L2TwoSidedMaterials.BindHierarchy(go, logIfPropsMissing: false, "map tile " + tile);
        if (MapTilePrefabInstantiatePolicy.MatchesPartName(part, MapTilePrefabInstantiatePolicy.StaticMeshesPartName))
        {
            L2StaticMeshSwaySystem.BindTile(tile, go);
            L2StaticMeshRenderFlagsSystem.BindTile(tile, go);
            L2StaticMeshLodCullSystem.BindTile(tile, go);
            L2StaticMeshBillboardSystem.BindTile(go);
            // Baked StaticMeshes still ship FBX URP Lit forks until tile rebake (#2842); upgrade leaf
            // chains after bind so streamed Elven Village / Mother Tree crowns are not flat cardboard.
            if (_instance != null)
                L2Ue2MaterialRuntime.EnsureOn(_instance.gameObject);
            L2Ue2MaterialRuntime.RebuildHierarchyAll(go);
        }
    }

    /// <summary>
    /// Binds the baked prefab roots of an additive tile scene (l2_lobby) through
    /// <see cref="BindMapTilePart"/>. A missing StaticMeshes root is an error.
    /// </summary>
    static void BindTileScene(string tile, Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            FineageLog.Error(FineageLogCategory.World, "[TileBind] scene " + tile + " is not loaded");
            return;
        }
        // Re-entry with the scene still loaded: binding again would re-read swayed poses as placed.
        if (!MapTileBoundSceneRegistry.TryClaimSceneBind(scene))
            return;

        bool skipDecoPrefab = MapTileDecoBytesBinding.HasArchive(tile);

        GameObject[] roots = scene.GetRootGameObjects();
        GameObject terrainRoot = null;
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == tile)
                terrainRoot = roots[i];
        }

        if (terrainRoot != null)
            MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, terrainRoot.transform);

        // Same part names as InstantiateMapTilePrefabsCoreAsync; the scene keeps the
        // baked prefab names without the tile prefix.
        var parts = new HashSet<string>(StringComparer.Ordinal)
        {
            tile, tile + "_DecoLayer", "DecoLayer", "StaticMeshes", "SkyBackdrop", "Brushes", tile + "_AmbientSounds", "AmbientSounds"
        };
        bool staticMeshes = false;
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (!parts.Contains(root.name))
                continue;
            if (skipDecoPrefab && (root.name == "DecoLayer"
                || MapTilePrefabInstantiationOrder.IsDecoLayerPart(tile, root.name)))
            {
                Debug.LogError(
                    "[TileBind] scene " + tile
                    + " still has legacy DecoLayer root '" + root.name
                    + "' while " + tile + "_Deco.bytes is present; disabling legacy deco");
                root.SetActive(false);
                continue;
            }
            staticMeshes |= root.name == "StaticMeshes";
            BindMapTilePart(tile, root.name, root);
        }

        if (terrainRoot != null)
        {
            if (skipDecoPrefab)
                MapTileDecoBytesBinding.EnsureInstancedDeco(tile, terrainRoot.transform, out _);
            if (MapTileMovableStaticMeshBinding.HasArchive(tile))
                MapTileMovableStaticMeshBinding.EnsureSpawned(tile, terrainRoot.transform, out _);
        }
        else if (skipDecoPrefab)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[TileBind] scene " + tile + " has " + tile + "_Deco.bytes but no terrain root '" + tile + "'");
        }

        if (!staticMeshes)
        {
            FineageLog.Error(FineageLogCategory.World, "[TileBind] scene " + tile
                + " has no StaticMeshes root (Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab)");
        }
    }

    IEnumerator InstantiateMapTilePrefabsAsync(
        string tile,
        MapTileLoadInvocation invocation,
        MapTileLoadAttemptResult[] resultSink)
    {
        if (_prefabTiles.ContainsKey(tile))
        {
            _tileLoads.GetState(tile).MarkReadyWithoutInstantiatePass();
            resultSink[0] = MapTileLoadAttemptResult.PresentPrefab;
            yield break;
        }

        using (FineagePerfProfiling.TileLoad.Auto())
        {
            yield return InstantiateMapTilePrefabsCoreAsync(tile, invocation, resultSink);
        }
    }

    void RegisterTileInFlightRoot(string tile, GameObject root)
    {
        if (root == null)
            return;
        _tileInFlightRoots[tile] = root;
    }

    void AbandonStaleTileRoot(string tile, int generation, GameObject root)
    {
        if (!_tileLoads.IsCurrentPass(tile, generation))
        {
            if (root != null)
                UnityEngine.Object.Destroy(root);
            if (_tileInFlightRoots.TryGetValue(tile, out GameObject tracked) && tracked == root)
                _tileInFlightRoots.Remove(tile);
        }
    }

    static void WriteLoadResultCancelled(MapTileLoadAttemptResult[] resultSink)
    {
        if (resultSink != null && resultSink.Length > 0
            && resultSink[0].Outcome == MapTileLoadAttemptOutcome.None)
            resultSink[0] = MapTileLoadAttemptResult.Cancelled;
    }

    void AbandonStaleInstantiatePass(
        string tile,
        int generation,
        GameObject root,
        MapTileLoadAttemptResult[] resultSink)
    {
        AbandonStaleTileRoot(tile, generation, root);
        WriteLoadResultCancelled(resultSink);
    }

    void FailCurrentTileLoad(
        string tile,
        int generation,
        GameObject root,
        string message,
        MapTileLoadInvocation invocation,
        MapTileLoadAttemptResult[] resultSink)
    {
        if (!_tileLoads.IsCurrentPass(tile, generation))
        {
            AbandonStaleInstantiatePass(tile, generation, root, resultSink);
            return;
        }

        if (root != null)
            UnityEngine.Object.Destroy(root);
        _tileInFlightRoots.Remove(tile);
        _tileLoads.TryFailPass(tile, generation);
        Debug.LogError(message);
        if (resultSink != null && resultSink.Length > 0)
            resultSink[0] = MapTileLoadAttemptResult.Failed(message);

        if (invocation == MapTileLoadInvocation.WorldEntry)
            throw new InvalidOperationException(message);
    }

    IEnumerator InstantiateMapTilePrefabsCoreAsync(
        string tile,
        MapTileLoadInvocation invocation,
        MapTileLoadAttemptResult[] resultSink)
    {
        int generation = _tileLoads.BeginInstantiatePass(tile, out CancellationToken ct);
        GameObject root = null;

        string terrainPath = MapTilePrefabInstantiationOrder.TerrainResourcePath(tile);
        ResourceRequest terrainReq = Resources.LoadAsync<GameObject>(terrainPath);
        yield return terrainReq;
        if (!_tileLoads.IsCurrentPass(tile, generation))
        {
            WriteLoadResultCancelled(resultSink);
            yield break;
        }

        GameObject terrain = terrainReq.asset as GameObject;
#if UNITY_EDITOR
        if (terrain != null && MapTileStreamingEditModeTestHooks.ShouldTreatTerrainPrefabAsMissing(tile))
            terrain = null;
#endif
        if (terrain == null)
        {
            if (_tileLoads.IsCurrentPass(tile, generation))
            {
                MapTileMissingException missing = MapTileLoadPolicy.Missing(tile);
                if (invocation == MapTileLoadInvocation.WorldEntry)
                {
                    _tileLoads.TryFailPass(tile, generation);
                    throw missing;
                }

                FailCurrentTileLoad(tile, generation, root, missing.Message, invocation, resultSink);
            }

            yield break;
        }

        root = new GameObject(tile);
        RegisterTileInFlightRoot(tile, root);
        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded)
            SceneManager.MoveGameObjectToScene(root, game);

        IReadOnlyList<string> parts = MapTilePrefabInstantiationOrder.PrefabParts(tile);
        string decoBytesPath = MapTilePrefabInstantiationOrder.DecoBytesResourcePath(tile);
        ResourceRequest decoReq = Resources.LoadAsync<TextAsset>(decoBytesPath);
        yield return decoReq;
        if (!_tileLoads.IsCurrentPass(tile, generation))
        {
            AbandonStaleInstantiatePass(tile, generation, root, resultSink);
            yield break;
        }

        TextAsset decoArchive = decoReq.asset as TextAsset;
        bool skipDecoPrefab = decoArchive != null;
        int placed = 0;

        GameObject terrainGo = UnityEngine.Object.Instantiate(terrain, root.transform);
        terrainGo.name = terrain.name;
        MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, terrainGo.transform);
        terrainGo.transform.rotation = terrain.transform.rotation;
        BindMapTilePart(tile, tile, terrainGo);
        placed++;

        if (skipDecoPrefab
            && MapTileDecoBytesBinding.EnsureInstancedDeco(tile, root.transform, decoArchive, out _))
            placed++;

        if (MapTileMovableStaticMeshBinding.HasArchive(tile)
            && MapTileMovableStaticMeshBinding.EnsureSpawned(tile, root.transform, out _))
            placed++;

        for (int i = 0; i < parts.Count; i++)
        {
            string part = parts[i];
            if (MapTilePrefabInstantiationOrder.IsTerrainPart(tile, part))
                continue;
            if (skipDecoPrefab && MapTilePrefabInstantiationOrder.IsDecoLayerPart(tile, part))
                continue;

            string path = "Data/Maps/" + tile + "/" + part;
            ResourceRequest req = Resources.LoadAsync<GameObject>(path);
            yield return req;
            if (!_tileLoads.IsCurrentPass(tile, generation))
            {
                AbandonStaleInstantiatePass(tile, generation, root, resultSink);
                yield break;
            }

            GameObject prefab = req.asset as GameObject;
            bool requireInstantiate = MapTilePrefabInstantiatePolicy.IsMandatoryColliderPart(part);
            if (prefab == null)
            {
                if (requireInstantiate)
                {
                    FineageLog.Info(
                        FineageLogCategory.World,
                        "[TileLoad] optional absent prefab part '" + part + "' for tile " + tile
                        + " (Resources/" + path + ")");
                }

                continue;
            }

            if (!skipDecoPrefab && MapTilePrefabInstantiationOrder.IsDecoLayerPart(tile, part))
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "[Interlude deco] " + tile + ": no " + tile + "_Deco.bytes; loaded " + tile
                    + "_DecoLayer prefab, waiting for L2DC rebake");
            }

            GameObject go = null;
            if (MapTilePrefabInstantiatePolicy.PreferAsyncInstantiation(part))
            {
                yield return InstantiateMapTilePartAsync(prefab, root.transform, ct, result => go = result);
                if (!_tileLoads.IsCurrentPass(tile, generation))
                {
                    AbandonStaleInstantiatePass(tile, generation, root, resultSink);
                    yield break;
                }
            }
            else
            {
                go = UnityEngine.Object.Instantiate(prefab, root.transform);
                go.transform.SetPositionAndRotation(prefab.transform.position, prefab.transform.rotation);
            }

            if (go == null)
            {
                if (requireInstantiate && !ct.IsCancellationRequested)
                {
                    FailCurrentTileLoad(
                        tile,
                        generation,
                        root,
                        "[TileLoad] Instantiate returned null for mandatory part '" + part + "' on tile " + tile,
                        invocation,
                        resultSink);
                    yield break;
                }

                continue;
            }

            go.name = prefab.name;
            BindMapTilePart(tile, part, go);
            placed++;
        }

        if (!_tileLoads.IsCurrentPass(tile, generation))
        {
            AbandonStaleInstantiatePass(tile, generation, root, resultSink);
            yield break;
        }

        _prefabTiles[tile] = root;
        _tileInFlightRoots.Remove(tile);
        _tileLoads.TryCompletePass(tile, generation);
        resultSink[0] = MapTileLoadAttemptResult.PresentPrefab;
        FineageLog.Info(
            FineageLogCategory.World,
            "LoadSWMap prefab-tile '" + tile + "' placed=" + placed);
    }

    delegate void MapTilePartInstantiateResult(GameObject instance);

    IEnumerator InstantiateMapTilePartAsync(
        GameObject prefab,
        Transform parent,
        CancellationToken ct,
        MapTilePartInstantiateResult onComplete)
    {
        if (prefab == null)
        {
            onComplete(null);
            yield break;
        }

        var parameters = new InstantiateParameters
        {
            parent = parent,
            worldSpace = true,
            originalImmutable = true
        };

        AsyncInstantiateOperation<GameObject> op = UnityEngine.Object.InstantiateAsync(
            prefab,
            prefab.transform.position,
            prefab.transform.rotation,
            parameters,
            ct);
        while (!op.isDone)
        {
            if (ct.IsCancellationRequested)
            {
                op.Cancel();
                onComplete(null);
                yield break;
            }

            yield return null;
        }

        if (ct.IsCancellationRequested)
        {
            onComplete(null);
            yield break;
        }

        IReadOnlyList<GameObject> results = op.Result;
        GameObject go = results != null && results.Count > 0 ? results[0] : null;
        if (go != null)
            go.transform.SetPositionAndRotation(prefab.transform.position, prefab.transform.rotation);
        onComplete(go);
    }

    void CancelAllTileInstantiatePasses()
    {
        _tileLoads.CancelAll();
    }

    void DestroyPrefabTile(string tile)
    {
        _tileLoads.CancelInstantiatePass(tile);
        if (_tileInFlightRoots.TryGetValue(tile, out GameObject inFlight) && inFlight != null)
            UnityEngine.Object.Destroy(inFlight);
        _tileInFlightRoots.Remove(tile);

        if (!_prefabTiles.TryGetValue(tile, out GameObject root))
        {
            _tileLoads.ResetState(tile);
            return;
        }

        _prefabTiles.Remove(tile);
        if (root != null)
            UnityEngine.Object.Destroy(root);
        _tileLoads.ResetState(tile);
    }

    void DestroyAllPrefabTiles()
    {
        CancelAllTileInstantiatePasses();
        foreach (KeyValuePair<string, GameObject> pair in _tileInFlightRoots)
        {
            if (pair.Value != null)
                UnityEngine.Object.Destroy(pair.Value);
        }

        _tileInFlightRoots.Clear();
        foreach (KeyValuePair<string, GameObject> pair in _prefabTiles)
        {
            if (pair.Value != null)
                UnityEngine.Object.Destroy(pair.Value);
        }

        _prefabTiles.Clear();
        _tileLoads.ResetAllStates();
    }
}