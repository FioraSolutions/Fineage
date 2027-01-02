#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Streamable tile root for maps that carry TerrainInfo but have no retail height package (19_11 / 20_11).
/// Parents baked sky/brush/camera/static-mesh prefabs; root mesh comes from sky or brush bake output, not synthesized terrain.
/// </summary>
public static class L2InterludeShellTilePrefabBuilder
{
    static readonly string[] OptionalChildPrefabs =
    {
        "SkyBackdrop.prefab",
        "Brushes.prefab",
        "Cameras.prefab",
        "StaticMeshes.prefab",
    };

    static readonly string[] RootMeshAssetCandidates =
    {
        "SkyBackdrop_Mesh.asset",
        "Brushes_Mesh.asset",
    };

    public static bool TryBuild(string tileId, out string detail)
    {
        detail = null;
        if (!L2TerrainHeightAvailability.TryReadUnavailable(tileId, out _, out _))
        {
            detail = "tile is not marked retail-missing TerrainMap height";
            return false;
        }

        if (L2TerrainInfoParser.ParseTerrainInfo0Geometry(tileId) == null)
        {
            detail = "TerrainInfo0.txt geometry missing";
            return false;
        }

        string folder = L2InterludeMapPaths.TileAssetFolder(tileId);
        if (!TryResolveRootMeshAsset(folder, out Mesh rootMesh, out string meshDetail))
        {
            detail = meshDetail;
            return false;
        }

        var root = new GameObject(tileId);
        try
        {
            MapTileTerrainSheetPlacement.ApplyTerrainCorner(tileId, root.transform);
            L2TerrainLayerContract.Apply(root, tileId);

            var meshFilter = root.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = rootMesh;
            var meshRenderer = root.AddComponent<MeshRenderer>();
            if (!TryBindRootRendererMaterials(folder, meshRenderer, out string matDetail))
            {
                detail = matDetail;
                return false;
            }

            root.AddComponent<MeshCollider>().sharedMesh = rootMesh;

            int children = 0;
            foreach (string childName in OptionalChildPrefabs)
            {
                string assetPath = Path.Combine(folder, childName).Replace("\\", "/");
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                    continue;
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                children++;
            }

            string prefabPath = Path.Combine(folder, tileId + ".prefab").Replace("\\", "/");
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            detail = "shell streamable tile prefab (" + children + " child prefab(s), mesh from baked sky/brush)";
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static bool TryResolveRootMeshAsset(string folder, out Mesh mesh, out string detail)
    {
        mesh = null;
        detail = null;
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        foreach (string candidate in RootMeshAssetCandidates)
        {
            string assetPath = Path.Combine(folder, candidate).Replace("\\", "/");
            string abs = Path.Combine(projectRoot, assetPath);
            if (!File.Exists(abs))
                continue;
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh != null)
                return true;
        }

        detail = "no SkyBackdrop_Mesh.asset or Brushes_Mesh.asset under " + folder
            + "; bake sky or brushes before shell tile prefab";
        return false;
    }

    static bool TryBindRootRendererMaterials(string folder, MeshRenderer renderer, out string detail)
    {
        detail = null;
        if (TryCopyMaterialsFromChildPrefab(folder, "SkyBackdrop.prefab", renderer))
            return true;
        if (TryCopyMaterialsFromChildPrefab(folder, "Brushes.prefab", renderer))
            return true;

        detail = "no SkyBackdrop.prefab or Brushes.prefab with materials under " + folder;
        return false;
    }

    static bool TryCopyMaterialsFromChildPrefab(string folder, string prefabFileName, MeshRenderer renderer)
    {
        string assetPath = Path.Combine(folder, prefabFileName).Replace("\\", "/");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
            return false;
        MeshRenderer source = prefab.GetComponentInChildren<MeshRenderer>(true);
        if (source == null || source.sharedMaterials == null || source.sharedMaterials.Length == 0)
            return false;
        renderer.sharedMaterials = source.sharedMaterials;
        return true;
    }
}
#endif