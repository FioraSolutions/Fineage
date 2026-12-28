using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Retail Interlude shield slot materials (LineageWeaponsTex *_sh): two-sided cull comes from
/// <see cref="TryGetWeaponTwoSidedFlag"/> / ue2-weapon-twosided.tsv; alpha cutout only where UE2
/// FinalBlend AlphaTest or Texture.bMasked requires it (#2844).
/// </summary>
public static class L2WeaponShieldMaterial
{
    public const string CutoutTableRelative = "Data/Meta/Materials/ue2-weapon-shield-cutout.tsv";
    public const string TwoSidedTableRelative = "Data/Meta/Materials/ue2-weapon-twosided.tsv";

    /// <summary>UE2 plain Texture.bMasked default; matches weapon coverage clip (127/255).</summary>
    public const int DefaultMaskedAlphaRef = 127;

    static Dictionary<string, int> _cutoutByMaterial;
    static Dictionary<string, bool> _twoSidedByMaterial;

    /// <summary>Authoritative TwoSided / bTwoSided from LineageWeaponsTex.utx (#2547, #2844).</summary>
    public static bool TryGetWeaponTwoSidedFlag(string materialName, out bool twoSided)
    {
        twoSided = false;
        if (string.IsNullOrEmpty(materialName))
            return false;
        EnsureTwoSidedLoaded();
        return _twoSidedByMaterial.TryGetValue(materialName, out twoSided);
    }

    /// <summary>
    /// Returns whether <paramref name="materialName"/> is listed in the cutout catalog.
    /// <paramref name="alphaRef"/> is 0 when retail has no alpha test / no <c>bMasked</c>.
    /// </summary>
    public static bool TryGetCutoutAlphaRef(string materialName, out int alphaRef)
    {
        alphaRef = 0;
        if (string.IsNullOrEmpty(materialName))
            return false;
        EnsureCutoutLoaded();
        return _cutoutByMaterial.TryGetValue(materialName, out alphaRef);
    }

    public static bool ShieldNeedsCutout(int alphaRef) => alphaRef > 0;

    public static float CutoffForAlphaRef(int alphaRef) => Mathf.Clamp01(alphaRef / 255f);

    /// <summary>Apply alpha cutout when the authoritative table lists this shield stem; otherwise opaque.</summary>
    public static void ApplyCutout(Material material, string materialName)
    {
        if (material == null)
            return;

        if (!TryGetCutoutAlphaRef(materialName, out int alphaRef) || alphaRef <= 0)
        {
            material.SetFloat("_AlphaClip", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = -1;
            return;
        }

        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", CutoffForAlphaRef(alphaRef));
        material.SetFloat("_ZWrite", 1f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.SetOverrideTag("RenderType", "TransparentCutout");
        material.renderQueue = 2450;
        material.doubleSidedGI = true;
    }

    /// <summary>
    /// For regression tests: specularity-style alpha (no alpha=255 texels) loses almost all albedo under FinalBlend-style clip.
    /// </summary>
    public static float EstimateAlbedoCoverageAfterAlphaClip(Texture2D texture, int alphaRef)
    {
        if (texture == null || !texture.isReadable)
            return -1f;

        Color32[] pixels = texture.GetPixels32();
        int albedo = 0;
        int survive = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (p.r + p.g + p.b <= 16)
                continue;
            albedo++;
            if (p.a >= alphaRef)
                survive++;
        }

        if (albedo == 0)
            return 0f;
        return survive / (float)albedo;
    }

    public static int CountPixelsWithAlpha(Texture2D texture, byte alpha)
    {
        if (texture == null || !texture.isReadable)
            return -1;
        Color32[] pixels = texture.GetPixels32();
        int count = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a == alpha)
                count++;
        }

        return count;
    }

    static void EnsureCutoutLoaded()
    {
        if (_cutoutByMaterial != null)
            return;

        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string full = Path.Combine(Application.streamingAssetsPath, CutoutTableRelative);
        if (!File.Exists(full))
        {
            Debug.LogError("[L2WeaponShieldMaterial] missing cutout table " + full);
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

    static void EnsureTwoSidedLoaded()
    {
        if (_twoSidedByMaterial != null)
            return;

        var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        string full = Path.Combine(Application.streamingAssetsPath, TwoSidedTableRelative);
        if (!File.Exists(full))
        {
            Debug.LogError("[L2WeaponShieldMaterial] missing two-sided table " + full);
            _twoSidedByMaterial = map;
            return;
        }

        foreach (string raw in File.ReadAllLines(full))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("package\t"))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length < 4)
                continue;
            map[parts[1].Trim()] = string.Equals(parts[3].Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }

        _twoSidedByMaterial = map;
    }
}