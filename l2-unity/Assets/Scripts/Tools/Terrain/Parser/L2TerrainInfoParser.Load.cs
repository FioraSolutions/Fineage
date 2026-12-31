#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class L2TerrainInfoParser
{
    public static L2TerrainInfo ParseTerrainInfo0(string mapID) {
        string dataPath = L2InterludeMapPaths.TerrainInfo0AbsolutePath(mapID);
        if (!File.Exists(dataPath)) {
            Debug.LogError("[Interlude terrain] TerrainInfo0.txt not found for " + mapID + " at " + dataPath);
            return null;
        }

        var terrainInfo = new L2TerrainInfo();
        terrainInfo.mapName = mapID;
        terrainInfo.uvLayers = new List<L2TerrainLayer>();
        terrainInfo.decoLayers = new List<L2DecoLayer>();
        var quadWords = new Dictionary<int, int>();

        using (StreamReader reader = new StreamReader(dataPath)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                line = line.Trim();
                if (line.StartsWith("TerrainMap=")) {
                    terrainInfo.terrainMapPath = TextureUtils.GetHeightMapPath(line);
                } else if (line.StartsWith("GeneratedSectorCounter=")) {
                    terrainInfo.generatedSectorCounter = ParseGeneratedSectorCounter(line);
                } else if (line.StartsWith("TerrainScale=")) {
                    terrainInfo.terrainScale = ParseVector3(line);
                } else if (line.StartsWith("Location=")) {
                    terrainInfo.location = ParseVector3(line);
                } else if (TryParseQuadVisibilityLine(line, out int qi, out int qw)) {
                    quadWords[qi] = qw;
                } else if (line.StartsWith("Layer")) {
                    L2TerrainLayer layer = ParseL2TerrainLayer(line, mapID);
                    if (layer != null) {
                        terrainInfo.uvLayers.Add(layer);
                    }
                } else if (line.StartsWith("DecoLayers")) {
                    L2DecoLayer layer = ParseL2DecoLayer(line);
                    if (layer != null) {
                        terrainInfo.decoLayers.Add(layer);
                    }
                }
            }
        }

        // Without it the terrain size is 0 x 0 x 0 and TerrainToMesh bakes NaN heights (the tile mesh
        // then has min=(0,nan,0) bounds and no ground).
        if (terrainInfo.generatedSectorCounter <= 0) {
            throw new InvalidDataException(
                "[Interlude terrain] " + mapID + ": TerrainInfo0.txt has no GeneratedSectorCounter line (" + dataPath + ").");
        }

        ValidateOfficialUvLayers(mapID, terrainInfo.uvLayers);
        terrainInfo.quadVisibilityBitmap = FinalizeQuadVisibility(dataPath, quadWords);
        return terrainInfo;
    }

    /// <summary>
    /// Heightmap placement fields only (TerrainMap, scale, location, sector counter). Skips UV/deco
    /// parsing so batch verification can run on tiles with missing diffuse textures (e.g. 19_17).
    /// </summary>
    public static L2TerrainInfo ParseTerrainInfo0Geometry(string mapID)
    {
        string dataPath = L2InterludeMapPaths.TerrainInfo0AbsolutePath(mapID);
        if (!File.Exists(dataPath))
        {
            Debug.LogError("[Interlude terrain] TerrainInfo0.txt not found for " + mapID + " at " + dataPath);
            return null;
        }

        var terrainInfo = new L2TerrainInfo();
        terrainInfo.mapName = mapID;
        terrainInfo.uvLayers = new List<L2TerrainLayer>();
        terrainInfo.decoLayers = new List<L2DecoLayer>();
        var quadWords = new Dictionary<int, int>();

        using (StreamReader reader = new StreamReader(dataPath))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.StartsWith("TerrainMap="))
                    terrainInfo.terrainMapPath = TextureUtils.GetHeightMapPath(line);
                else if (line.StartsWith("GeneratedSectorCounter="))
                    terrainInfo.generatedSectorCounter = ParseGeneratedSectorCounter(line);
                else if (line.StartsWith("TerrainScale="))
                    terrainInfo.terrainScale = ParseVector3(line);
                else if (line.StartsWith("Location="))
                    terrainInfo.location = ParseVector3(line);
                else if (TryParseQuadVisibilityLine(line, out int qi, out int qw))
                    quadWords[qi] = qw;
            }
        }

        if (terrainInfo.generatedSectorCounter <= 0)
        {
            throw new InvalidDataException(
                "[Interlude terrain] " + mapID + ": TerrainInfo0.txt has no GeneratedSectorCounter line (" + dataPath + ").");
        }

        terrainInfo.quadVisibilityBitmap = FinalizeQuadVisibility(dataPath, quadWords);
        return terrainInfo;
    }

    private static int ParseGeneratedSectorCounter(string line) {
        string valueText = line.Substring(line.IndexOf('=') + 1).Trim();
        if (!int.TryParse(valueText, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int counter) || counter <= 0) {
            throw new InvalidDataException(
                "[Interlude terrain] invalid GeneratedSectorCounter line '" + line + "' (expected a positive integer).");
        }

        return counter;
    }

    private static Vector3 ParseVector3(string line) {
        int equalsIndex = line.IndexOf('=');
        string valueString = line.Substring(equalsIndex + 1, line.Length - equalsIndex - 2);
        string[] valueParts = valueString.Split(',');
        float x = float.Parse(valueParts[0].Substring(valueParts[0].IndexOf('=') + 1));
        float y = float.Parse(valueParts[1].Substring(valueParts[1].IndexOf('=') + 1));
        float z = float.Parse(valueParts[2].Substring(valueParts[2].IndexOf('=') + 1));
        return new Vector3(x, y, z);
    }
}
#endif
