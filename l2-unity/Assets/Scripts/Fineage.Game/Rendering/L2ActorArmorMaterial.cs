using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Retail Interlude paperdoll armor (SysTextures race <c>*_mNNN_tNN_[ulbg]</c>): alpha cutout comes from
/// UE2 FinalBlend / Shader <c>AlphaTest</c> or <c>OB_Masked</c> when props exist, else the authoritative
/// catalog <see cref="CutoutTableRelative"/> (built from props + retail diffuse alpha, #3532).
/// </summary>
public static class L2ActorArmorMaterial
{
    public const string CutoutTableRelative = "Data/Meta/Materials/ue2-actor-armor-cutout.tsv";

    static Dictionary<string, int> _cutoutByMaterial;

    public static bool TryGetCutoutAlphaRef(string materialName, out int alphaRef)
    {
        alphaRef = 0;
        if (string.IsNullOrEmpty(materialName))
            return false;
        EnsureLoaded();
        return _cutoutByMaterial.TryGetValue(L2ActorMaterialSetup.NormalizePropsKey(materialName), out alphaRef);
    }

    public static bool ArmorNeedsCutout(int alphaRef) => alphaRef > 0;

    public static float CutoffForAlphaRef(int alphaRef) => Mathf.Clamp01(alphaRef / 255f);

    /// <summary>True for committed race armor texture stems (not face/hair).</summary>
    public static bool IsArmorBodyMaterialName(string materialOrTextureName)
    {
        if (string.IsNullOrEmpty(materialOrTextureName))
            return false;
        string key = L2ActorMaterialSetup.NormalizePropsKey(materialOrTextureName);
        if (L2ActorMaterialSetup.NamingImpliesCutout(key))
            return false;
        return System.Text.RegularExpressions.Regex.IsMatch(
            key,
            @"^[A-Za-z]+_m\d+_t\d+_[ulbg]$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }

    static void EnsureLoaded()
    {
        if (_cutoutByMaterial != null)
            return;

        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string full = Path.Combine(Application.streamingAssetsPath, CutoutTableRelative);
        if (!File.Exists(full))
        {
            Debug.LogError("[L2ActorArmorMaterial] missing cutout table " + full);
            _cutoutByMaterial = map;
            return;
        }

        foreach (string raw in File.ReadAllLines(full))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("package\t"))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length < 3)
                continue;
            if (!int.TryParse(parts[2].Trim(), out int alphaRef))
                continue;
            map[parts[1].Trim()] = alphaRef;
        }

        _cutoutByMaterial = map;
    }
}