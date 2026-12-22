using System;
using System.Collections;
using System.Collections.Generic;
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
        if (part == "StaticMeshes")
        {
            L2StaticMeshSwaySystem.BindTile(tile, go);
            L2StaticMeshBillboardSystem.BindTile(go);
        }
    }

    static readonly HashSet<int> BoundTileScenes = new HashSet<int>();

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
        // Re-entry (Re-Login) finds the scene already loaded and bound; binding again
        // would re-read the swayed pose as the placed pose.
        if (!BoundTileScenes.Add(scene.handle))
            return;

        // Same part names as InstantiateMapTilePrefabsCoreAsync; the scene keeps the
        // baked prefab names without the tile prefix.
        var parts = new HashSet<string>(StringComparer.Ordinal)
        {
            tile, tile + "_DecoLayer", "DecoLayer", "StaticMeshes", "Brushes", tile + "_AmbientSounds", "AmbientSounds"
        };
        bool staticMeshes = false;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            if (!parts.Contains(root.name))
                continue;
            staticMeshes |= root.name == "StaticMeshes";
            BindMapTilePart(tile, root.name, root);
        }

        if (!staticMeshes)
        {
            FineageLog.Error(FineageLogCategory.World, "[TileBind] scene " + tile
                + " has no StaticMeshes root (Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab)");
        }
    }

    IEnumerator InstantiateMapTilePrefabsAsync(string tile)
    {
        if (_prefabTiles.ContainsKey(tile))
            yield break;

        using (FineagePerfProfiling.TileLoad.Auto())
        {
            yield return InstantiateMapTilePrefabsCoreAsync(tile);
        }
    }

    IEnumerator InstantiateMapTilePrefabsCoreAsync(string tile)
    {
        string terrainPath = MapTilePrefabInstantiationOrder.TerrainResourcePath(tile);
        ResourceRequest terrainReq = Resources.LoadAsync<GameObject>(terrainPath);
        yield return terrainReq;
        GameObject terrain = terrainReq.asset as GameObject;
        if (terrain == null)
        {
            _worldStreaming = false;
            _streamingBusy = false;
            throw MapTileLoadPolicy.Missing(tile);
        }

        var root = new GameObject(tile);
        Scene game = SceneManager.GetSceneByName(_gameScene);
        if (game.IsValid() && game.isLoaded)
            SceneManager.MoveGameObjectToScene(root, game);

        IReadOnlyList<string> parts = MapTilePrefabInstantiationOrder.PrefabParts(tile);
        string decoBytesPath = MapTilePrefabInstantiationOrder.DecoBytesResourcePath(tile);
        ResourceRequest decoReq = Resources.LoadAsync<TextAsset>(decoBytesPath);
        yield return decoReq;
        TextAsset decoArchive = decoReq.asset as TextAsset;
        bool skipDecoPrefab = decoArchive != null;
        int placed = 0;

        GameObject terrainGo = UnityEngine.Object.Instantiate(terrain, root.transform);
        terrainGo.name = terrain.name;
        MapTileTerrainSheetPlacement.ApplyTerrainCorner(tile, terrainGo.transform);
        terrainGo.transform.rotation = terrain.transform.rotation;
        BindMapTilePart(tile, tile, terrainGo);
        placed++;

        if (skipDecoPrefab)
        {
            var decoGo = new GameObject(tile + MapTilePrefabInstantiationOrder.DecoArchiveSuffix);
            decoGo.transform.SetParent(root.transform, false);
            int decoLayer = LayerMask.NameToLayer("Deco");
            if (decoLayer < 0)
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "[Interlude deco] " + tile + ": physics layer 'Deco' is missing");
                decoLayer = 0;
            }
            decoGo.layer = decoLayer;
            decoGo.AddComponent<L2DecoInstancedRenderer>().SetArchive(decoArchive);
            placed++;
        }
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
            GameObject prefab = req.asset as GameObject;
            if (prefab == null)
                continue;
            if (!skipDecoPrefab && MapTilePrefabInstantiationOrder.IsDecoLayerPart(tile, part))
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "[Interlude deco] " + tile + ": no " + tile + "_Deco.bytes; loaded " + tile
                    + "_DecoLayer prefab, waiting for L2DC rebake");
            }
            GameObject go = UnityEngine.Object.Instantiate(prefab, root.transform);
            go.name = prefab.name;
            go.transform.SetPositionAndRotation(prefab.transform.position, prefab.transform.rotation);
            BindMapTilePart(tile, part, go);
            placed++;
        }

        _prefabTiles[tile] = root;
        FineageLog.Info(
            FineageLogCategory.World,
            "LoadSWMap prefab-tile '" + tile + "' placed=" + placed);
    }

    void DestroyPrefabTile(string tile)
    {
        if (!_prefabTiles.TryGetValue(tile, out GameObject root))
            return;
        _prefabTiles.Remove(tile);
        if (root != null)
            UnityEngine.Object.Destroy(root);
    }

    void DestroyAllPrefabTiles()
    {
        foreach (KeyValuePair<string, GameObject> pair in _prefabTiles)
        {
            if (pair.Value != null)
                UnityEngine.Object.Destroy(pair.Value);
        }
        _prefabTiles.Clear();
    }
}
