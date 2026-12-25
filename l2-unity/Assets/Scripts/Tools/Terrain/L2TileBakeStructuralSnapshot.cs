#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Lightweight structural fingerprint of a tile's baked StaticMeshes + UnityTerrain assets.</summary>
[Serializable]
public sealed class L2TileBakeStructuralSnapshot
{
    [Serializable]
    public struct LayerCount
    {
        public int layer;
        public int count;
    }

    [Serializable]
    public struct MeshColliderCount
    {
        public string meshKey;
        public int count;
    }

    public string tileId;
    public int meshFilterCount;
    public int meshColliderCount;
    public int missingScriptComponents;
    public int missingMaterialSlots;
    public LayerCount[] layerHistogram = Array.Empty<LayerCount>();
    public MeshColliderCount[] meshColliderCountsByMesh = Array.Empty<MeshColliderCount>();
    public bool terrainDataFound;
    public int terrainReferencedLayerCount;
    public int terrainLayersWithNullDiffuse;

    // Converted terrain mesh prefab (<tile>/<tile>.prefab), checked by L2ConvertedTerrainValidator.
    public bool convertedTerrainFound;
    public int convertedMeshVertices;
    public int convertedMeshTriangles;
    public int convertedEnabledOverlayCount;
    public int convertedSourceOverlayCount;
    public int convertedSplatWidth;
    public int convertedSplatHeight;

    public static L2TileBakeStructuralSnapshot Capture(string tileId)
    {
        if (string.IsNullOrWhiteSpace(tileId))
            throw new ArgumentException("tile id is required", nameof(tileId));

        var snap = new L2TileBakeStructuralSnapshot { tileId = tileId.Trim() };
        string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(snap.tileId);
        string prefabAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", prefabPath));
        if (!File.Exists(prefabAbs))
        {
            throw new FileNotFoundException(
                "[TileBakeValidate] missing StaticMeshes.prefab at '" + prefabPath + "'", prefabAbs);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new InvalidOperationException("[TileBakeValidate] cannot load " + prefabPath);

        var layerCounts = new Dictionary<int, int>();
        var collidersByMesh = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null)
                continue;
            snap.meshFilterCount++;
            int layer = mf.gameObject.layer;
            layerCounts.TryGetValue(layer, out int n);
            layerCounts[layer] = n + 1;

            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null)
                continue;
            Material[] mats = mr.sharedMaterials;
            if (mats == null)
            {
                snap.missingMaterialSlots++;
                continue;
            }

            if (mats.Length == 0)
                snap.missingMaterialSlots++;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null)
                    snap.missingMaterialSlots++;
            }
        }

        foreach (MeshCollider mc in prefab.GetComponentsInChildren<MeshCollider>(true))
        {
            if (mc == null || !mc.enabled || mc.sharedMesh == null)
                continue;
            snap.meshColliderCount++;
            string meshKey = ColliderMeshKey(mc.sharedMesh);
            collidersByMesh.TryGetValue(meshKey, out int c);
            collidersByMesh[meshKey] = c + 1;
        }

        foreach (Component c in prefab.GetComponentsInChildren<Component>(true))
        {
            if (c == null)
                snap.missingScriptComponents++;
        }

        snap.layerHistogram = layerCounts
            .OrderBy(kv => kv.Key)
            .Select(kv => new LayerCount { layer = kv.Key, count = kv.Value })
            .ToArray();
        snap.meshColliderCountsByMesh = collidersByMesh
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new MeshColliderCount { meshKey = kv.Key, count = kv.Value })
            .ToArray();

        CaptureTerrain(snap);
        CaptureConvertedTerrain(snap);
        return snap;
    }

    /// <summary>Errors from the last converted-terrain check, keyed by tile. Not serialized.</summary>
    [NonSerialized] public List<string> convertedTerrainErrors = new List<string>();

    static void CaptureConvertedTerrain(L2TileBakeStructuralSnapshot snap)
    {
        L2ConvertedTerrainValidator.Result r = L2ConvertedTerrainValidator.Validate(snap.tileId);
        snap.convertedTerrainFound = r.prefabFound;
        snap.convertedMeshVertices = r.meshVertices;
        snap.convertedMeshTriangles = r.meshTriangles;
        snap.convertedEnabledOverlayCount = r.enabledOverlayCount;
        snap.convertedSourceOverlayCount = r.sourceOverlayCount;
        snap.convertedSplatWidth = r.splatWidth;
        snap.convertedSplatHeight = r.splatHeight;
        snap.convertedTerrainErrors = r.errors;
    }

    static string ColliderMeshKey(Mesh mesh)
    {
        if (mesh == null)
            return "(null)";
        string path = AssetDatabase.GetAssetPath(mesh);
        if (!string.IsNullOrEmpty(path))
            return path.Replace('\\', '/');
        return mesh.name ?? "(unnamed)";
    }

    static void CaptureTerrain(L2TileBakeStructuralSnapshot snap)
    {
        string terrainDataPath = Path.Combine(
                L2InterludeMapPaths.TerrainAssetFolder(snap.tileId),
                snap.tileId + ".asset")
            .Replace('\\', '/');
        string terrainDataAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", terrainDataPath));
        if (!File.Exists(terrainDataAbs))
        {
            snap.terrainDataFound = false;
            return;
        }

        TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainDataPath);
        if (data == null)
        {
            snap.terrainDataFound = false;
            return;
        }

        snap.terrainDataFound = true;
        if (data.terrainLayers == null)
        {
            snap.terrainReferencedLayerCount = 0;
            return;
        }

        snap.terrainReferencedLayerCount = data.terrainLayers.Length;
        snap.terrainLayersWithNullDiffuse = CountBrokenDiffuse(data.terrainLayers);
    }

    /// <summary>
    /// Referenced <see cref="TerrainLayer"/> slots with null diffuse or a non-persistent in-memory texture.
    /// </summary>
    public static int CountBrokenDiffuse(TerrainLayer[] layers)
    {
        if (layers == null || layers.Length == 0)
            return 0;
        int broken = 0;
        for (int i = 0; i < layers.Length; i++)
        {
            TerrainLayer layer = layers[i];
            if (layer == null || layer.diffuseTexture == null
                || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(layer.diffuseTexture)))
            {
                broken++;
            }
        }

        return broken;
    }

    public static bool TryLoadBaseline(string assetPath, out L2TileBakeStructuralSnapshot baseline, out string error)
    {
        baseline = null;
        error = null;
        if (string.IsNullOrEmpty(assetPath))
        {
            error = "baseline path is empty";
            return false;
        }

        string abs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        if (!File.Exists(abs))
        {
            error = "baseline file missing at " + assetPath;
            return false;
        }

        try
        {
            baseline = JsonUtility.FromJson<L2TileBakeStructuralSnapshot>(File.ReadAllText(abs));
        }
        catch (Exception ex)
        {
            error = "baseline parse failed: " + ex.Message;
            return false;
        }

        if (baseline == null || string.IsNullOrEmpty(baseline.tileId))
        {
            error = "baseline JSON is empty or missing tileId";
            return false;
        }

        return true;
    }

    public void SaveBaseline(string assetPath)
    {
        string abs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        Directory.CreateDirectory(Path.GetDirectoryName(abs) ?? string.Empty);
        File.WriteAllText(abs, JsonUtility.ToJson(this, prettyPrint: true));
    }

    public string FormatLayerHistogram()
    {
        if (layerHistogram == null || layerHistogram.Length == 0)
            return "(empty)";
        return string.Join(
            ", ",
            layerHistogram.Select(e => "L" + e.layer + "=" + e.count));
    }

    static Dictionary<int, int> LayerDict(LayerCount[] entries)
    {
        var dict = new Dictionary<int, int>();
        if (entries == null)
            return dict;
        for (int i = 0; i < entries.Length; i++)
            dict[entries[i].layer] = entries[i].count;
        return dict;
    }

    static Dictionary<string, int> MeshColliderDict(MeshColliderCount[] entries)
    {
        var dict = new Dictionary<string, int>(StringComparer.Ordinal);
        if (entries == null)
            return dict;
        for (int i = 0; i < entries.Length; i++)
        {
            if (string.IsNullOrEmpty(entries[i].meshKey))
                continue;
            dict[entries[i].meshKey] = entries[i].count;
        }
        return dict;
    }

    public bool MatchesBaseline(L2TileBakeStructuralSnapshot baseline, out string diffReport)
    {
        diffReport = null;
        if (baseline == null)
        {
            diffReport = "baseline is null";
            return false;
        }

        var deltas = new List<string>();
        if (meshFilterCount != baseline.meshFilterCount)
            deltas.Add("meshFilterCount " + meshFilterCount + " (expected " + baseline.meshFilterCount + ")");
        if (meshColliderCount != baseline.meshColliderCount)
            deltas.Add("meshColliderCount " + meshColliderCount + " (expected " + baseline.meshColliderCount + ")");
        if (missingScriptComponents != baseline.missingScriptComponents)
            deltas.Add("missingScriptComponents " + missingScriptComponents + " (expected "
                + baseline.missingScriptComponents + ")");
        if (missingMaterialSlots != baseline.missingMaterialSlots)
            deltas.Add("missingMaterialSlots " + missingMaterialSlots + " (expected "
                + baseline.missingMaterialSlots + ")");
        if (terrainDataFound != baseline.terrainDataFound)
            deltas.Add("terrainDataFound " + terrainDataFound + " (expected " + baseline.terrainDataFound + ")");
        if (terrainReferencedLayerCount != baseline.terrainReferencedLayerCount)
            deltas.Add("terrainReferencedLayerCount " + terrainReferencedLayerCount + " (expected "
                + baseline.terrainReferencedLayerCount + ")");
        if (convertedTerrainFound != baseline.convertedTerrainFound)
            deltas.Add("convertedTerrainFound " + convertedTerrainFound + " (expected " + baseline.convertedTerrainFound + ")");
        if (convertedMeshVertices != baseline.convertedMeshVertices)
            deltas.Add("convertedMeshVertices " + convertedMeshVertices + " (expected " + baseline.convertedMeshVertices + ")");
        if (convertedMeshTriangles != baseline.convertedMeshTriangles)
            deltas.Add("convertedMeshTriangles " + convertedMeshTriangles + " (expected " + baseline.convertedMeshTriangles + ")");
        if (convertedEnabledOverlayCount != baseline.convertedEnabledOverlayCount)
            deltas.Add("convertedEnabledOverlayCount " + convertedEnabledOverlayCount + " (expected " + baseline.convertedEnabledOverlayCount + ")");
        if (convertedSourceOverlayCount != baseline.convertedSourceOverlayCount)
            deltas.Add("convertedSourceOverlayCount " + convertedSourceOverlayCount + " (expected " + baseline.convertedSourceOverlayCount + ")");
        if (convertedSplatWidth != baseline.convertedSplatWidth || convertedSplatHeight != baseline.convertedSplatHeight)
            deltas.Add("convertedSplatSize " + convertedSplatWidth + "x" + convertedSplatHeight + " (expected "
                + baseline.convertedSplatWidth + "x" + baseline.convertedSplatHeight + ")");
        if (terrainLayersWithNullDiffuse != baseline.terrainLayersWithNullDiffuse)
            deltas.Add("terrainLayersWithNullDiffuse " + terrainLayersWithNullDiffuse + " (expected "
                + baseline.terrainLayersWithNullDiffuse + ")");

        var actualLayers = LayerDict(layerHistogram);
        var expectedLayers = LayerDict(baseline.layerHistogram);
        var allLayerKeys = new HashSet<int>(actualLayers.Keys);
        allLayerKeys.UnionWith(expectedLayers.Keys);
        foreach (int layer in allLayerKeys.OrderBy(x => x))
        {
            actualLayers.TryGetValue(layer, out int actual);
            expectedLayers.TryGetValue(layer, out int expected);
            if (actual != expected)
                deltas.Add("layer L" + layer + " count " + actual + " (expected " + expected + ")");
        }

        var actualMeshes = MeshColliderDict(meshColliderCountsByMesh);
        var expectedMeshes = MeshColliderDict(baseline.meshColliderCountsByMesh);
        var allMeshKeys = new HashSet<string>(actualMeshes.Keys, StringComparer.Ordinal);
        allMeshKeys.UnionWith(expectedMeshes.Keys);
        foreach (string meshKey in allMeshKeys.OrderBy(x => x, StringComparer.Ordinal))
        {
            actualMeshes.TryGetValue(meshKey, out int actual);
            expectedMeshes.TryGetValue(meshKey, out int expected);
            if (actual != expected)
                deltas.Add("colliders on '" + meshKey + "' " + actual + " (expected " + expected + ")");
        }

        if (deltas.Count == 0)
            return true;

        diffReport = string.Join("; ", deltas);
        return false;
    }
}

/// <summary>Compares captured tile bake output to baselines (generated via <c>--write-baseline</c>).</summary>
public static class L2TileBakeRegressionValidator
{
    public const string BaselinesRoot = "Assets/Editor/EditModeTests/TileBakeBaselines";

    public static string BaselineAssetPath(string tileId) =>
        BaselinesRoot + "/" + tileId + ".json";

    public static bool TryValidateCaptured(
        L2TileBakeStructuralSnapshot captured,
        out string report,
        string baselineAssetPath = null)
    {
        report = null;
        if (captured == null)
        {
            report = "capture is null";
            return false;
        }

        string path = baselineAssetPath ?? BaselineAssetPath(captured.tileId);
        if (!L2TileBakeStructuralSnapshot.TryLoadBaseline(path, out L2TileBakeStructuralSnapshot baseline, out string loadError))
        {
            report = loadError;
            return false;
        }

        if (!string.Equals(captured.tileId, baseline.tileId, StringComparison.Ordinal))
        {
            report = "tile id " + captured.tileId + " does not match baseline " + baseline.tileId;
            return false;
        }

        if (captured.MatchesBaseline(baseline, out string diff))
            return true;

        report = "structural regression on " + captured.tileId + ": " + diff
            + " | actual layers {" + captured.FormatLayerHistogram() + "}";
        return false;
    }

    /// <summary>
    /// Validates a tile. <paramref name="terrainGeneratedInThisRun"/> is true when the same CLI invocation
    /// ran GenerateTerrain: then TerrainLayer slots with null diffuse are a hard error (the generator must
    /// write persistent diffuse bindings). On committed data (<c>--validate-only</c>) they are a warning,
    /// because the converter never reads diffuse textures from <c>TerrainData.terrainLayers</c>.
    /// </summary>
    public static bool TryValidateTile(string tileId, out string report, string baselineAssetPath = null, bool terrainGeneratedInThisRun = false)
    {
        try
        {
            L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture(tileId);
            bool ok = TryValidateCaptured(captured, out report, baselineAssetPath);
            var problems = new List<string>();
            if (!ok)
                problems.Add(report);
            if (captured.convertedTerrainErrors != null)
                problems.AddRange(captured.convertedTerrainErrors);
            if (captured.terrainLayersWithNullDiffuse > 0)
            {
                string msg = "[TileBakeValidate] " + tileId + ": terrainLayersWithNullDiffuse="
                    + captured.terrainLayersWithNullDiffuse + " of " + captured.terrainReferencedLayerCount
                    + " TerrainLayer slots in UnityTerrain/" + tileId + ".asset";
                if (terrainGeneratedInThisRun)
                    problems.Add(msg + " right after GenerateTerrain; the generator must bind persistent diffuse textures");
                else
                    Debug.LogWarning(msg + " (warning: committed TerrainData; the converter reads diffuse textures from TerrainInfo/.t3d, not from TerrainData.terrainLayers)");
            }
            if (problems.Count == 0)
            {
                report = null;
                return true;
            }
            report = string.Join(" | ", problems);
            return false;
        }
        catch (Exception ex)
        {
            report = ex.Message;
            return false;
        }
    }

    public static bool TryWriteBaseline(
        string tileId,
        out string report,
        string baselineAssetPath = null,
        bool allowBrokenBaseline = false)
    {
        report = null;
        try
        {
            L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture(tileId);
            string path = baselineAssetPath ?? BaselineAssetPath(tileId);
            return TryWriteCapturedBaseline(captured, path, allowBrokenBaseline, out report);
        }
        catch (Exception ex)
        {
            report = ex.Message;
            return false;
        }
    }

    public static bool TryWriteCapturedBaseline(
        L2TileBakeStructuralSnapshot captured,
        string baselineAssetPath,
        bool allowBrokenBaseline,
        out string report)
    {
        report = null;
        if (captured == null)
        {
            report = "capture is null";
            return false;
        }

        // terrainLayersWithNullDiffuse does not block a baseline: on committed data it is a warning.
        if (!allowBrokenBaseline
            && (captured.missingScriptComponents > 0
                || captured.missingMaterialSlots > 0
                || (captured.convertedTerrainErrors != null && captured.convertedTerrainErrors.Count > 0)))
        {
            report = "refusing to write baseline for " + captured.tileId
                + ": convertedTerrainErrors=" + (captured.convertedTerrainErrors == null ? 0 : captured.convertedTerrainErrors.Count)
                + (captured.convertedTerrainErrors != null && captured.convertedTerrainErrors.Count > 0 ? " [" + string.Join("; ", captured.convertedTerrainErrors) + "]" : "")
                + " missingScriptComponents=" + captured.missingScriptComponents
                + " missingMaterialSlots=" + captured.missingMaterialSlots
                + " (pass --allow-broken-baseline to override)";
            return false;
        }

        captured.SaveBaseline(baselineAssetPath);
        report = "wrote baseline " + baselineAssetPath + " (meshFilters=" + captured.meshFilterCount
            + " meshColliders=" + captured.meshColliderCount + " terrainDataFound="
            + captured.terrainDataFound + ")";
        return true;
    }
}
#endif