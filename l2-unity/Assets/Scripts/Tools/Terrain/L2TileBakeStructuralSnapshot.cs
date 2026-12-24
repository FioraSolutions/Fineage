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

    public string tileId;
    public int meshFilterCount;
    public int meshColliderCount;
    public int missingScriptComponents;
    public int missingMaterialSlots;
    public LayerCount[] layerHistogram = Array.Empty<LayerCount>();
    public int terrainReferencedLayerCount;
    public int terrainLayersWithNullDiffuse;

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
            if (mc != null && mc.enabled && mc.sharedMesh != null)
                snap.meshColliderCount++;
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

        CaptureTerrain(snap);
        return snap;
    }

    static void CaptureTerrain(L2TileBakeStructuralSnapshot snap)
    {
        string terrainDataPath = Path.Combine(
                L2InterludeMapPaths.TerrainAssetFolder(snap.tileId),
                snap.tileId + ".asset")
            .Replace('\\', '/');
        if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", terrainDataPath))))
            return;

        TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainDataPath);
        if (data == null || data.terrainLayers == null)
            return;

        snap.terrainReferencedLayerCount = data.terrainLayers.Length;
        for (int i = 0; i < data.terrainLayers.Length; i++)
        {
            TerrainLayer layer = data.terrainLayers[i];
            if (layer == null || layer.diffuseTexture == null)
                snap.terrainLayersWithNullDiffuse++;
        }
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

    static Dictionary<int, int> ToDict(LayerCount[] entries)
    {
        var dict = new Dictionary<int, int>();
        if (entries == null)
            return dict;
        for (int i = 0; i < entries.Length; i++)
            dict[entries[i].layer] = entries[i].count;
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
        if (baseline.terrainReferencedLayerCount > 0 || terrainReferencedLayerCount > 0)
        {
            if (terrainReferencedLayerCount != baseline.terrainReferencedLayerCount)
                deltas.Add("terrainReferencedLayerCount " + terrainReferencedLayerCount + " (expected "
                    + baseline.terrainReferencedLayerCount + ")");
            if (terrainLayersWithNullDiffuse != baseline.terrainLayersWithNullDiffuse)
                deltas.Add("terrainLayersWithNullDiffuse " + terrainLayersWithNullDiffuse + " (expected "
                    + baseline.terrainLayersWithNullDiffuse + ")");
        }

        var actualLayers = ToDict(layerHistogram);
        var expectedLayers = ToDict(baseline.layerHistogram);
        var allLayerKeys = new HashSet<int>(actualLayers.Keys);
        allLayerKeys.UnionWith(expectedLayers.Keys);
        foreach (int layer in allLayerKeys.OrderBy(x => x))
        {
            actualLayers.TryGetValue(layer, out int actual);
            expectedLayers.TryGetValue(layer, out int expected);
            if (actual != expected)
                deltas.Add("layer L" + layer + " count " + actual + " (expected " + expected + ")");
        }

        if (deltas.Count == 0)
            return true;

        diffReport = string.Join("; ", deltas);
        return false;
    }
}

/// <summary>Compares captured tile bake output to committed baselines (PR 2 regression gate).</summary>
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

    public static bool TryValidateTile(string tileId, out string report, string baselineAssetPath = null)
    {
        try
        {
            L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture(tileId);
            return TryValidateCaptured(captured, out report, baselineAssetPath);
        }
        catch (Exception ex)
        {
            report = ex.Message;
            return false;
        }
    }
}
#endif