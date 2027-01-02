using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Retail <c>Texture.bTwoSided</c> (and related flags) for plain UE2 textures that have no Shader
/// <c>*.props.txt</c> row in <see cref="L2TwoSidedMaterials"/>. Authoritative table:
/// StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv.
/// </summary>
public static class L2Ue2PlainTextureFlags
{
    public const string TableRelative = "Data/Meta/Materials/ue2-world-texture-flags.tsv";

    static Dictionary<string, Row> _byKey;

    struct Row
    {
        public bool Masked;
        public bool AlphaTexture;
        public bool TwoSided;
    }

    static void EnsureLoaded()
    {
        if (_byKey != null)
            return;
        _byKey = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
        string path = Path.Combine(Application.streamingAssetsPath, TableRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[Ue2TextureFlags] table missing " + path);
            return;
        }
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 5)
            {
                Debug.LogError("[Ue2TextureFlags] unparseable line " + (i + 1) + " in " + path);
                continue;
            }
            string key = Key(cells[0], cells[1]);
            _byKey[key] = new Row
            {
                Masked = cells[2] == "1",
                AlphaTexture = cells[3] == "1",
                TwoSided = cells[4] == "1",
            };
        }
    }

    static string Key(string package, string texture) =>
        (package ?? "").Trim().ToLowerInvariant() + "\0" + (texture ?? "").Trim().ToLowerInvariant();

    static string Stem(string textureName) =>
        L2ActorMaterialSetup.NormalizePropsKey(textureName);

    public static bool TryHasTableRow(string package, string textureName)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(textureName))
            return false;
        return _byKey.ContainsKey(Key(package, Stem(textureName)));
    }

    public static bool TryGetTwoSided(string package, string textureName, out bool twoSided)
    {
        EnsureLoaded();
        twoSided = false;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(textureName))
            return false;
        return _byKey.TryGetValue(Key(package, Stem(textureName)), out Row row) && (twoSided = row.TwoSided);
    }

    /// <summary>
    /// Retail plain <c>UTexture.bMasked</c> (hard alpha-test cutout). Never conflated with
    /// <see cref="TryGetBareAlphaBlend"/> (<c>bAlphaTexture</c> smooth alpha on bare slots).
    /// </summary>
    public static bool TryGetMaskedCutout(string package, string textureName, out bool maskedCutout)
    {
        EnsureLoaded();
        maskedCutout = false;
        if (string.IsNullOrEmpty(textureName))
            return false;
        string stem = Stem(textureName);
        if (!string.IsNullOrEmpty(package) && _byKey.TryGetValue(Key(package, stem), out Row row))
        {
            maskedCutout = row.Masked;
            return row.Masked;
        }
        if (!string.IsNullOrEmpty(package) && TryHasTableRow(package, textureName))
            return false;
        if (L2ActorMaterialSetup.IsOriginalMaskedTexture(stem))
        {
            maskedCutout = true;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Retail <c>bAlphaTexture</c> on a bare static-mesh <c>UTexture</c>: alpha-blended opacity
    /// (same SrcAlpha / InvSrcAlpha path as OB_Normal + Opacity Shader), not <see cref="TryGetMaskedCutout"/>.
    /// </summary>
    public static bool TryGetBareAlphaBlend(string package, string textureName, out bool alphaBlend)
    {
        EnsureLoaded();
        alphaBlend = false;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(textureName))
            return false;
        if (!_byKey.TryGetValue(Key(package, Stem(textureName)), out Row row))
            return false;
        alphaBlend = row.AlphaTexture && !row.Masked;
        return alphaBlend;
    }

    /// <summary>Parse npcgrp-style refs: LineageMonstersTex.fox_t00.</summary>
    public static bool TryGetTwoSidedFromQualified(string qualifiedTextureRef, out bool twoSided)
    {
        twoSided = false;
        if (string.IsNullOrEmpty(qualifiedTextureRef))
            return false;
        string name = qualifiedTextureRef.Trim();
        int dot = name.IndexOf('.');
        if (dot <= 0 || dot >= name.Length - 1)
            return false;
        return TryGetTwoSided(name.Substring(0, dot), name.Substring(dot + 1), out twoSided);
    }

}