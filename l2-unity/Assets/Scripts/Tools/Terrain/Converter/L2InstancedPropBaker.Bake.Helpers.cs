#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static partial class L2InstancedPropBaker
{
    /// <summary>
    /// Bakes the deco layer of the tile selected in <c>Shnok/0 (batch tile bake)</c>. There is no
    /// per-map menu: a tile is data, not a code path.
    /// </summary>
    [MenuItem("L2/Map/Bake deco layer of selected tile to instances")]
    public static void BakeSelectedTileDeco()
    {
        string tileId = L2InterludeTileBatchWindow.SelectedTileId;
        if (string.IsNullOrEmpty(tileId))
        {
            Debug.LogError(
                "[L2InstancedPropBaker] no tile selected; open Shnok/0 (batch tile bake) and pick one.");
            return;
        }

        BakeDecoPrefab(
            L2InterludeMapPaths.TileAssetFolder(tileId) + "/DecoLayer.prefab",
            L2InterludeMapPaths.TileAssetFolder(tileId) + "/" + tileId + "_DecoInstances.asset");
    }

    public static void BakeDecoPrefab(
        string prefabPath,
        string setPath,
        float maxDrawDistance = 30f,
        int layer = -1)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError("[L2InstancedPropBaker] missing prefab " + prefabPath);
            return;
        }

        if (layer < 0)
        {
            layer = LayerMask.NameToLayer("Deco");
        }

        GameObject instance = Object.Instantiate(prefab);
        instance.name = prefab.name;
        L2InstancedPropSet set = ReplaceHierarchyWithInstances(
            instance,
            setPath,
            castShadows: false,
            maxDrawDistance: maxDrawDistance,
            layer: layer);

        if (set == null)
        {
            Object.DestroyImmediate(instance);
            return;
        }

        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2InstancedPropBaker] " + prefabPath + " is now instanced ("
                  + set.instanceCount + " props, " + set.batches.Length + " batches).");
    }
}
#endif
