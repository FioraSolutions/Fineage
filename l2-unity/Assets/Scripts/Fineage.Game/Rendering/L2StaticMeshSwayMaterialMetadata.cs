using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Per-material retail <c>Frequency</c> as serialized <c>_SwaySpeed</c> on committed tree materials.
/// Derived from <see cref="L2StaticMeshSwayData.MeshTableRelative"/> and the material slots bake.
/// Actor motion uses the same Frequency via <see cref="L2StaticMeshSwaySystem"/>; this table does
/// not drive shaders (#2009).
/// </summary>
public static class L2StaticMeshSwayMaterialMetadata
{
    public const string SwaySpeedProperty = "_SwaySpeed";
    public const float BarkSwaySpeed = 1f;

    const string SlotsRelative = "Data/Meta/World/ue2-staticmesh-material-slots.tsv";

    static Dictionary<string, Entry> _byMaterialKey;
    static bool _loaded;

    sealed class Entry
    {
        public float SwaySpeed;
    }

    /// <summary>
    /// Writes retail <c>_SwaySpeed</c> when this shader package + material name is used on a sway mesh slot.
    /// </summary>
    public static void ApplySwaySpeed(Material material, string texturePackage, string materialName)
    {
        if (material == null || string.IsNullOrEmpty(texturePackage) || string.IsNullOrEmpty(materialName))
            return;
        EnsureLoaded();
        string key = Key(texturePackage, materialName);
        if (!_byMaterialKey.TryGetValue(key, out Entry entry))
            return;
        if (!material.HasProperty(SwaySpeedProperty))
            return;
        material.SetFloat(SwaySpeedProperty, entry.SwaySpeed);
    }

    /// <summary>
    /// Assigns the <c>L2/World/Tree*</c> shader family from the material role index and applies sway speed metadata.
    /// </summary>
    public static void EnsureTreeLeafShader(Material material, L2Ue2MaterialChain.Eval eval, string propsPackage)
    {
        if (material == null || eval == null || string.IsNullOrEmpty(propsPackage))
            return;
        L2Ue2MaterialApply.ApplyWorldShaderForRole(material, eval, propsPackage);
        ApplySwaySpeed(material, propsPackage, eval.MaterialName);
    }

    public static bool TryGetExpectedSwaySpeed(string texturePackage, string materialName, out float speed)
    {
        speed = 0f;
        EnsureLoaded();
        if (string.IsNullOrEmpty(texturePackage) || string.IsNullOrEmpty(materialName))
            return false;
        if (!_byMaterialKey.TryGetValue(Key(texturePackage, materialName), out Entry entry))
            return false;
        speed = entry.SwaySpeed;
        return true;
    }

    static string Key(string package, string materialName) =>
        package.ToLowerInvariant() + "\t" + materialName.ToLowerInvariant();

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _byMaterialKey = new Dictionary<string, Entry>(StringComparer.Ordinal);
        string meshPath = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.MeshTableRelative);
        string slotsPath = Path.Combine(Application.streamingAssetsPath, SlotsRelative);
        if (!File.Exists(meshPath))
        {
            Debug.LogError("[StaticMeshSwayMaterial] missing " + meshPath);
            return;
        }
        if (!File.Exists(slotsPath))
        {
            Debug.LogError("[StaticMeshSwayMaterial] missing " + slotsPath);
            return;
        }
        var meshFreq = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(meshPath))
        {
            if (line.StartsWith("mesh\t", StringComparison.Ordinal))
                continue;
            string[] c = line.Split('\t');
            if (c.Length != 5 || c[2] != "1")
                continue;
            if (!float.TryParse(c[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float freq))
            {
                Debug.LogError("[StaticMeshSwayMaterial] unparseable Frequency in " + meshPath + " for mesh " + c[0]);
                continue;
            }
            meshFreq[c[0].ToLowerInvariant()] = freq;
        }

        string[] slotLines = File.ReadAllLines(slotsPath);
        for (int i = 0; i < slotLines.Length; i++)
        {
            string line = slotLines[i];
            if (i == 0 && line.StartsWith("mesh\t", StringComparison.Ordinal))
                continue;
            if (string.IsNullOrEmpty(line))
                continue;
            string[] c = line.Split('\t');
            if (c.Length < 8)
            {
                Debug.LogError("[StaticMeshSwayMaterial] " + slotsPath + ":" + (i + 1) + " unparseable slot row");
                continue;
            }
            string mesh = c[0];
            if (!meshFreq.TryGetValue(mesh.ToLowerInvariant(), out float freq))
                continue;
            string mclass = c[6];
            if (mclass != "Shader" && mclass != "Texture")
                continue;
            string materialPath = c[7];
            if (!TryParseMaterialPath(materialPath, out string pkg, out string name))
            {
                Debug.LogError("[StaticMeshSwayMaterial] " + slotsPath + ":" + (i + 1)
                    + " bad material_path " + materialPath);
                continue;
            }
            string key = Key(pkg, name);
            float speed = mclass == "Texture" ? BarkSwaySpeed : freq;
            if (_byMaterialKey.TryGetValue(key, out Entry prev))
            {
                if (speed > prev.SwaySpeed + 1e-4f)
                    prev.SwaySpeed = speed;
                continue;
            }
            _byMaterialKey[key] = new Entry { SwaySpeed = speed };
        }
    }

    static bool TryParseMaterialPath(string materialPath, out string package, out string name)
    {
        package = null;
        name = null;
        string[] parts = materialPath.Split('.');
        if (parts.Length < 2)
            return false;
        package = parts[0];
        name = parts[parts.Length - 1];
        return true;
    }

    /// <summary>Test-only: reload after replacing StreamingAssets tables.</summary>
    public static void ReloadForEditor()
    {
        _loaded = false;
        _byMaterialKey = null;
        EnsureLoaded();
    }
}