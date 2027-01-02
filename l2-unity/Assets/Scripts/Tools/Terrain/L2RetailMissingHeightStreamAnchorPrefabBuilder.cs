#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Streamable tile root for maps listed in
/// <c>docs/interlude-ref/world/retail-missing-terrain-height-utx.tsv</c> (19_11 / 20_11).
/// The anchor only carries world corner placement; sky, brushes, and static meshes
/// load as separate prefab parts (<see cref="MapTilePrefabInstantiationOrder"/>).
/// </summary>
public static class L2RetailMissingHeightStreamAnchorPrefabBuilder
{
    static readonly string[] PrerequisitePrefabs =
    {
        "SkyBackdrop.prefab",
        "Brushes.prefab",
    };

    public static bool TryBuild(string tileId, out string detail)
    {
        detail = null;
        if (!L2TerrainHeightAvailability.TryReadUnavailable(tileId, out _, out _))
        {
            detail = "tile is not marked retail-missing TerrainMap height";
            return false;
        }

        string terrainInfoPath = L2InterludeMapPaths.TerrainInfo0AbsolutePath(tileId);
        if (!File.Exists(terrainInfoPath))
        {
            detail = "TerrainInfo0.txt missing at " + terrainInfoPath;
            return false;
        }

        string folder = L2InterludeMapPaths.TileAssetFolder(tileId);
        if (!AnyPrerequisitePrefab(folder, out string missingDetail))
        {
            detail = missingDetail;
            return false;
        }

        var root = new GameObject(tileId);
        try
        {
            MapTileTerrainSheetPlacement.ApplyTerrainCorner(tileId, root.transform);

            string prefabPath = Path.Combine(folder, tileId + ".prefab").Replace("\\", "/");
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            detail = "retail-missing height stream anchor (no terrain mesh; sky/brushes are separate prefab parts)";
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static bool AnyPrerequisitePrefab(string folder, out string detail)
    {
        detail = null;
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        foreach (string fileName in PrerequisitePrefabs)
        {
            string assetPath = Path.Combine(folder, fileName).Replace("\\", "/");
            if (File.Exists(Path.Combine(projectRoot, assetPath))
                && AssetDatabase.LoadAssetAtPath<GameObject>(assetPath) != null)
                return true;
        }

        detail = "no SkyBackdrop.prefab or Brushes.prefab under " + folder
            + "; bake sky or brushes before stream anchor";
        return false;
    }
}
#endif