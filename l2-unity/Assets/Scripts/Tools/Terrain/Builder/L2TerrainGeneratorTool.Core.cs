#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGeneratorTool : MonoBehaviour
{
    /// <summary>
    /// Legacy single-step menu entries. The tile is whatever the batch window selects; there is no
    /// baked-in tile id, so <c>l2_lobby</c> is not a special case here.
    /// </summary>
    [MenuItem("Shnok/4. [Terrain] Generate terrain for selected tile")]
    static void GenerateTerrain()
    {
        string tileId = L2InterludeTileBatchWindow.SelectedTileId;
        if (string.IsNullOrEmpty(tileId))
        {
            Debug.LogError("[Interlude terrain] no tile selected; open Shnok/0 (batch tile bake) and pick one.");
            return;
        }

        GenerateTerrainForMap(tileId);
    }

    [MenuItem("Shnok/3. [StaticMeshes] Generate static meshes for selected tile")]
    static void GenerateStaticMeshes()
    {
        string tileId = L2InterludeTileBatchWindow.SelectedTileId;
        if (string.IsNullOrEmpty(tileId))
        {
            Debug.LogError("[Interlude static meshes] no tile selected; open Shnok/0 (batch tile bake) and pick one.");
            return;
        }

        GenerateStaticMeshesForMap(tileId, L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees);
    }
}
#endif
