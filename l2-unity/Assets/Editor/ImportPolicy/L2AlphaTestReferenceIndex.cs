#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// The alpha-test reference of a texture for mip coverage preservation: the original
/// Shader.AlphaRef (a 0..255 byte, AlphaFunc GREATER) of the AlphaTest materials that use
/// the texture as Diffuse or Opacity. The material's evaluator writes the same byte as
/// <c>_Cutoff = AlphaRef / 255</c>, so the mip chain keeps the coverage the material tests
/// against instead of a global 0.5.
///
/// Source of truth is the committed UE2 props (<c>Textures/**/*.props.txt</c>) joined to
/// textures through <c>ue2-texture-index.tsv</c>. Two cutout materials that disagree on one
/// texture are an error naming both; a texture no cutout material uses has no reference and
/// the importer leaves Unity's default, which nothing reads.
/// </summary>
public static class L2AlphaTestReferenceIndex
{
    const string TextureIndexRelative = "StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv";
    const string TexturesRelative = "Resources/Data/Textures";

    static readonly Regex PropLine = new Regex(@"^(\w+) = (.*)$", RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex TextureRef = new Regex(@"^Texture'([^']+)'$", RegexOptions.Compiled);

    // texture short name (lower case) -> alpha reference as a 0..1 float. UE2 names are
    // unique across the extracted packages that matter here (a cutout texture's props say
    // Texture'elf_color.name' while the png lives under another folder), so the short name
    // is the join key, the same as L2Ue2MaterialApply.PickTexturePath.
    static Dictionary<string, float> _byTexture;
    // "Assets/Resources/Data/Textures/pkg/name" (lower case, no extension) -> short name.
    static Dictionary<string, string> _keyByAssetPath;

    public static void Invalidate()
    {
        _byTexture = null;
        _keyByAssetPath = null;
    }

    /// <summary>
    /// False for AlphaRef 0. Coverage at reference 0 is "alpha &gt; 0", which no alpha scale
    /// changes, so Unity's coverage search runs to its minimum scale and every mip below mip0
    /// quantizes to alpha 0 (bald crowns past the first mip on Talking Island: msleaf1,
    /// msforestleaf1, msdzleaf1). Such a texture keeps plain mips.
    /// </summary>
    public static bool PreservesCoverage(float reference) => reference > 0f;

    /// <summary>The 0..1 reference for the texture at <paramref name="assetPath"/>, or false when no cutout material uses it.</summary>
    public static bool TryGet(string assetPath, out float reference)
    {
        reference = 0f;
        EnsureLoaded();
        if (string.IsNullOrEmpty(assetPath))
            return false;
        string withoutExt = Path.ChangeExtension(assetPath.Replace('\\', '/'), null).ToLowerInvariant();
        return _keyByAssetPath.TryGetValue(withoutExt, out string key)
            && _byTexture.TryGetValue(key, out reference);
    }

    static void EnsureLoaded()
    {
        if (_byTexture != null && _keyByAssetPath != null)
            return;
        _byTexture = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        _keyByAssetPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string indexPath = Path.Combine(Application.dataPath, TextureIndexRelative);
        if (!File.Exists(indexPath))
        {
            Debug.LogError("[AlphaRef] texture index missing: " + indexPath);
            return;
        }

        string[] lines = File.ReadAllLines(indexPath);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length < 3 || cells[0].Length == 0)
                continue;
            // name, package, resource_path (Resources-relative, no extension); the index lists some assets twice
            string assetKey = ("Assets/Resources/" + cells[2]).ToLowerInvariant();
            _keyByAssetPath[assetKey] = cells[0];
        }

        string texturesRoot = Path.Combine(Application.dataPath, TexturesRelative);
        if (!Directory.Exists(texturesRoot))
        {
            Debug.LogError("[AlphaRef] textures folder missing: " + texturesRoot);
            return;
        }

        var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(texturesRoot, "*.props.txt", SearchOption.AllDirectories))
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in PropLine.Matches(File.ReadAllText(file)))
                fields[m.Groups[1].Value] = m.Groups[2].Value.Trim();
            if (!fields.TryGetValue("AlphaTest", out string alphaTest) || alphaTest != "true")
                continue;
            if (!fields.TryGetValue("AlphaRef", out string refText) || !int.TryParse(refText, out int alphaRef))
            {
                Debug.LogError("[AlphaRef] material " + Path.GetFileName(file) + " has AlphaTest=true and no readable AlphaRef (" + file + ")");
                continue;
            }

            float reference = alphaRef / 255f;
            foreach (string slot in new[] { "Diffuse", "Opacity" })
            {
                if (!fields.TryGetValue(slot, out string value))
                    continue;
                Match texture = TextureRef.Match(value);
                if (!texture.Success)
                    continue;
                string key = L2Ue2MaterialChain.ShortName(texture.Groups[1].Value);
                if (_byTexture.TryGetValue(key, out float existing))
                {
                    if (Mathf.Abs(existing - reference) > 1e-6f)
                        Debug.LogError("[AlphaRef] texture " + key + " is used by cutout materials with different AlphaRef: "
                            + owner[key] + " (" + Mathf.RoundToInt(existing * 255f) + ") vs "
                            + Path.GetFileName(file) + " (" + alphaRef + ")");
                    continue;
                }
                _byTexture[key] = reference;
                owner[key] = Path.GetFileName(file);
            }
        }
    }
}
#endif
