#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    /// <summary>
    /// Rebakes only <c>_Alphamap.asset</c> in place (same guid). Does not touch
    /// <c>_Layer.asset</c>, mesh, mat, or prefab — safe while #2818 owns diffuse arrays.
    /// </summary>
    public static bool RebakeAlphamapForMap(string mapName)
    {
        mapToConvert = mapName;
        saveAssets = true;
        L2TerrainInfo terrainInfo = L2TerrainInfoParser.ParseTerrainInfo0(mapName);
        if (terrainInfo == null)
        {
            Debug.LogError("[TerrainAlphamapRebake] " + mapName + ": no TerrainInfo0 metadata.");
            return false;
        }

        grid = TerrainGridSpec.ReadHeightmap(terrainInfo.terrainMapPath, mapName);
        string saveFolder = Path.Combine("Assets", "Resources", "Data", "Maps", mapName);
        string saveAlphamapPath = Path.Combine(saveFolder, mapName + "_Alphamap.asset").Replace("\\", "/");

        if (AssetDatabase.LoadAssetAtPath<Texture2DArray>(saveAlphamapPath) == null)
        {
            Debug.LogError("[TerrainAlphamapRebake] " + mapName + ": missing " + saveAlphamapPath);
            return false;
        }

        var host = new GameObject("_AlphamapRebakeGen_" + mapName)
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        try
        {
            texture2DArrayGenerator = host.AddComponent<Texture2DArrayGenerator>();
            Texture2DArray built = BuildAlphamapArray(saveFolder, terrainInfo, texture2DArrayGenerator);
            if (built == null)
            {
                Debug.LogError("[TerrainAlphamapRebake] " + mapName + ": alphamap build returned null.");
                return false;
            }

            Texture2DArray persisted = Texture2DArrayGenerator.SaveTexture2DArray(built, saveAlphamapPath);
            if (persisted != null && !ReferenceEquals(persisted, built))
                UnityEngine.Object.DestroyImmediate(built);
            AssetDatabase.SaveAssets();
            Texture2DArray logged = persisted ?? built;
            Debug.Log("[TerrainAlphamapRebake] " + mapName + ": wrote " + saveAlphamapPath
                + " (" + logged.width + "x" + logged.height + "x" + logged.depth + ")");
            return true;
        }
        finally
        {
            texture2DArrayGenerator = null;
            UnityEngine.Object.DestroyImmediate(host);
        }
    }
}
#endif