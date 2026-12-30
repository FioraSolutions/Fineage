#if (UNITY_EDITOR)
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter : MonoBehaviour {
    public static string mapToConvert;

    /// <summary>
    /// The tile sheet for the current bake: heightmap size, vertex/quad counts, index
    /// format and the splat-mask mapping all come from it.
    /// </summary>
    public static TerrainGridSpec grid;

    private static bool saveAssets = true;
    private static bool optimizeMesh = true;
    private static bool convertTerrain = true;
    /// <summary>When false, only mesh/safenet/prefab collider are written; committed _Mat keeps layer arrays.</summary>
    private static bool writeTerrainMaterial = true;
    private static bool convertDecoLayer = true;
    private static bool createMapSafenet = true;

    private static GameObject converterBakeHost;
    private static TerrainToMesh terrainToMesh;
    private static Texture2DArrayGenerator texture2DArrayGenerator;
    private static Terrain terrainToConvert;
    private static L2TerrainInfo currentTerrainInfo;


}
#endif
