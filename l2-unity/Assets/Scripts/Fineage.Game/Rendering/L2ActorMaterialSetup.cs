using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Applies Interlude UE2 material flags (alpha test, two-sided, alpha ref) to
/// L2/World/ActorModulate2X materials for NPCs, monsters, and paperdoll pieces.
/// Shared by import batches and runtime validation.
/// </summary>
public static partial class L2ActorMaterialSetup
{
    public const string ActorShaderName = "L2/World/ActorModulate2X";
    public const float DefaultCutoff = 0.498039216f;

    public enum SurfaceMode
    {
        OpaqueBody,
        AlphaCutout,
        HiddenCollisionOnly,
    }

    public struct SetupResult
    {
        public SurfaceMode mode;
        public bool applied;
        public string detail;
        public bool propsFound;
    }

    /// <summary>
    /// Resolve cutout vs opaque from UE2 props, then material/mesh naming heuristics.
    /// </summary>
    public static SetupResult Resolve(string materialOrTextureName, IReadOnlyDictionary<string, string> propsByName)
    {
        var result = new SetupResult { mode = SurfaceMode.OpaqueBody, propsFound = false };
        if (string.IsNullOrEmpty(materialOrTextureName))
        {
            result.detail = "empty material name";
            return result;
        }

        string key = NormalizePropsKey(materialOrTextureName);
        if (propsByName != null && propsByName.Count > 0)
        {
            L2Ue2ShaderProps.PropsInfo ue2 = L2Ue2ShaderProps.Analyze(key, propsByName);
            if (!string.IsNullOrEmpty(ue2.propsPath))
                result.propsFound = true;
            if (ue2.mode == L2Ue2ShaderProps.RenderMode.HiddenCollisionOnly)
            {
                result.mode = SurfaceMode.HiddenCollisionOnly;
                result.detail = ue2.detail;
                return result;
            }

            if (ue2.alphaTest || ue2.mode == L2Ue2ShaderProps.RenderMode.MaskedCutout)
            {
                result.mode = SurfaceMode.AlphaCutout;
                result.detail = "UE2 AlphaTest props=" + ue2.propsPath;
                return result;
            }

            if (ue2.mode == L2Ue2ShaderProps.RenderMode.Opaque && !ue2.alphaTest)
            {
                if (!L2ActorArmorMaterial.IsArmorBodyMaterialName(key))
                {
                    result.mode = SurfaceMode.OpaqueBody;
                    result.detail = "UE2 opaque";
                    return result;
                }
            }

            if (!result.propsFound && !string.IsNullOrEmpty(ue2.detail))
                result.detail = ue2.detail;
        }

        string propsKey = NormalizePropsKey(materialOrTextureName);
        if (propsByName != null && propsByName.Count > 0
            && TryAnalyzeArmorUe2Props(propsKey, propsByName, out int propsAlphaRef, out string propsDetail))
        {
            result.propsFound = true;
            result.mode = SurfaceMode.AlphaCutout;
            result.detail = propsDetail + " alphaRef=" + propsAlphaRef;
            return result;
        }

        if (L2ActorArmorMaterial.TryGetCutoutAlphaRef(propsKey, out int tableAlphaRef)
            && L2ActorArmorMaterial.ArmorNeedsCutout(tableAlphaRef))
        {
            result.mode = SurfaceMode.AlphaCutout;
            result.detail = "ue2-actor-armor-cutout.tsv alphaRef=" + tableAlphaRef;
            return result;
        }

        if (IsOriginalOpaqueSpecularShader(materialOrTextureName))
        {
            result.mode = SurfaceMode.OpaqueBody;
            result.detail = "UE2 Shader opaque SpecularityMask";
            return result;
        }

        if (!result.propsFound && IsOriginalMaskedTexture(materialOrTextureName))
        {
            result.mode = SurfaceMode.AlphaCutout;
            result.detail = "UE2 Texture bMasked";
            return result;
        }

        if (NamingImpliesCutout(materialOrTextureName))
        {
            result.mode = SurfaceMode.AlphaCutout;
            result.detail = result.propsFound
                ? "naming cutout (props had no AlphaTest)"
                : "naming cutout (no props for " + key + ")";
            return result;
        }

        return result;
    }

    /// <summary>
    /// Paperdoll armor often stores FinalBlend props on the stem or the nested <c>_sh</c> Shader export.
    /// </summary>
    internal static bool TryAnalyzeArmorUe2Props(
        string propsKey,
        IReadOnlyDictionary<string, string> propsByName,
        out int alphaRef,
        out string detail)
    {
        alphaRef = 0;
        detail = null;
        if (!L2ActorArmorMaterial.IsArmorBodyMaterialName(propsKey))
            return false;

        foreach (string candidate in new[] { propsKey, propsKey + "_sh" })
        {
            L2Ue2ShaderProps.PropsInfo ue2 = L2Ue2ShaderProps.Analyze(candidate, propsByName);
            if (string.IsNullOrEmpty(ue2.propsPath))
                continue;
            if (ue2.mode == L2Ue2ShaderProps.RenderMode.Opaque
                && !ue2.alphaTest)
                continue;

            if (ue2.alphaTest || ue2.mode == L2Ue2ShaderProps.RenderMode.MaskedCutout)
            {
                alphaRef = ue2.alphaRef > 0 ? ue2.alphaRef : 128;
                detail = "UE2 armor props " + candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Plain UE2 Texture objects used as NPC/monster skins carry their own bMasked flag
    /// (DXT1 1-bit alpha = cut-out). They have no Shader props, so the props path never saw
    /// the mask and only the naming rule decided cutout: masked body skins such as
    /// a_guard_FDarkElf_m00_t00_b01 (bMasked, bTwoSided) stayed opaque and drew the black
    /// masked texels of the cloak/back (#2335). Table generated from the original packages.
    /// </summary>
    public const string MaskedTextureTableRelative = "Data/Meta/Materials/ue2-texture-masked.tsv";
    static HashSet<string> _maskedTextures;

    public static bool IsOriginalMaskedTexture(string materialOrTextureName)
    {
        if (string.IsNullOrEmpty(materialOrTextureName))
            return false;
        if (_maskedTextures == null)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string path = Path.Combine(Application.streamingAssetsPath, MaskedTextureTableRelative);
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] cells = line.Split('	');
                    if (cells.Length < 2 || cells[0] == "package")
                        continue;
                    set.Add(cells[1].Trim());
                }
            }
            else
            {
                Debug.LogError("[L2ActorMaterial] masked texture table missing " + path);
            }
            _maskedTextures = set;
        }
        return _maskedTextures.Contains(NormalizePropsKey(materialOrTextureName));
    }

    /// <summary>
    /// UE2 Shader objects with OutputBlending=OB_Normal, AlphaTest=false, Opacity=None, and a
    /// non-None SpecularityMask (e.g. Olympiad Manager helmet a_fighterguild_master_MHuman_m00_t00_h
    /// and sword claymore_t00_wp, guards *_t00_h, monsters *_t01). Their texture alpha channel is
    /// the specularity mask, NEVER transparency/cutout (#2499). Table generated from original packages.
    /// </summary>
    public const string OpaqueSpecularShaderTableRelative = "Data/Meta/Materials/ue2-shader-opaque-specular.tsv";
    static HashSet<string> _opaqueSpecularShaders;

    public static bool IsOriginalOpaqueSpecularShader(string materialOrTextureName)
    {
        if (string.IsNullOrEmpty(materialOrTextureName))
            return false;
        if (_opaqueSpecularShaders == null)
            _opaqueSpecularShaders = LoadOpaqueSpecularShaderTable();
        return _opaqueSpecularShaders.Contains(NormalizePropsKey(materialOrTextureName));
    }

    static HashSet<string> LoadOpaqueSpecularShaderTable()
    {
        string path = Path.Combine(Application.streamingAssetsPath, OpaqueSpecularShaderTableRelative);
        if (!File.Exists(path))
        {
            string msg = "[L2ActorMaterial] opaque specular shader table missing " + path;
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadAllLines(path))
        {
            string[] cells = line.Split('	');
            if (cells.Length < 2 || cells[0] == "package")
                continue;
            set.Add(cells[1].Trim());
        }

        if (set.Count == 0)
        {
            string msg = "[L2ActorMaterial] opaque specular shader table has no shader rows " + path;
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }

        return set;
    }

    public static bool NamingImpliesCutout(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        string n = name.ToLowerInvariant();
        if (n.EndsWith("_t01") || n.EndsWith("_t02") || n.EndsWith("_t03"))
            return true;
        if (n.Contains("_t00_h") || n.Contains("_m00_ah") || n.Contains("_m00_bh"))
            return true;
        if (n.EndsWith("_ah") || n.EndsWith("_bh"))
            return true;
        if (n.Contains("_wand") || n.Contains("_wing"))
            return true;
        return false;
    }

    public static string NormalizePropsKey(string materialOrTextureName)
    {
        string n = materialOrTextureName;
        int slash = Math.Max(n.LastIndexOf('/'), n.LastIndexOf('\\'));
        if (slash >= 0 && slash < n.Length - 1)
            n = n.Substring(slash + 1);
        if (n.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            n = n.Substring(0, n.Length - 4);
        return n;
    }

    public static bool MaterialLooksLikeActorOpaqueMismatch(Material mat)
    {
        if (mat == null || IsOriginalOpaqueSpecularShader(mat.name))
            return false;

        var props = CollectPropsIndex(null);
        SetupResult resolve = Resolve(mat.name, props);
        bool expectsCutout = resolve.mode == SurfaceMode.AlphaCutout;
        if (!expectsCutout)
            return false;

        if (mat.shader == null || mat.shader.name.IndexOf("ActorModulate2X", StringComparison.Ordinal) < 0)
            return true;
        return !L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat);
    }

    public static void LogOpaqueAlphaMismatch(Material mat, string meshContext)
    {
        if (mat == null)
            return;
        Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
        string texName = tex != null ? tex.name : "(none)";
        Debug.LogError(
            "[L2ActorMaterial] alpha-tested slot on opaque setup mesh="
            + (meshContext ?? "?")
            + " material="
            + mat.name
            + " texture="
            + texName
            + " shader="
            + (mat.shader != null ? mat.shader.name : "(null)"));
    }

    static readonly HashSet<string> LoggedMissingBaseMap = new();

    public static void ClearMissingBaseMapLogForTests() => LoggedMissingBaseMap.Clear();

    public static bool MaterialHasBaseMap(Material mat)
    {
        if (mat == null)
            return false;
        if (mat.HasProperty("_BaseMap"))
            return mat.GetTexture("_BaseMap") != null;
        if (mat.HasProperty("_MainTex"))
            return mat.GetTexture("_MainTex") != null;
        return false;
    }

    public static void LogMissingBaseMapOnce(Material mat, string meshContext)
    {
        if (mat == null || MaterialHasBaseMap(mat))
            return;

        string key = (meshContext ?? "?") + "@" + mat.name + "@" + mat.GetInstanceID();
        if (!LoggedMissingBaseMap.Add(key))
            return;

        Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
        if (tex == null && mat.HasProperty("_MainTex"))
            tex = mat.GetTexture("_MainTex");
        string texName = tex != null ? tex.name : "(null)";

        FineageLog.Error(
            FineageLogCategory.World,
            "[L2ActorMaterial] missing BaseMap mesh=\""
            + (meshContext ?? "?")
            + "\" material=\""
            + mat.name
            + "\" texture=\""
            + texName
            + "\" shader=\""
            + (mat.shader != null ? mat.shader.name : "(null)")
            + "\"");
    }

    /// <summary>
    /// Basename -> props path for actor materials. Committed props come from the one index
    /// (<see cref="L2TwoSidedMaterials.PropsIndexRelative"/>, written by
    /// tools/interlude-extract/build_ue2_props_index.py), SysTextures rows first because
    /// actor skins live there (<c>Data/SysTextures/&lt;pkg&gt;/Materials/</c>), then Textures.
    /// <paramref name="extraRoots"/> are raw umodel export folders (tools only) and win.
    /// </summary>
    public static Dictionary<string, string> CollectPropsIndex(IEnumerable<string> extraRoots)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (extraRoots != null)
        {
            foreach (string root in extraRoots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                {
                    Debug.LogError("[ActorMaterial] props export root missing: " + root);
                    continue;
                }
                foreach (string f in Directory.GetFiles(root, "*.props.txt", SearchOption.AllDirectories))
                {
                    string leaf = Path.GetFileName(f).Replace(".props.txt", "");
                    if (!map.ContainsKey(leaf))
                        map[leaf] = f;
                }
            }
        }

        string indexPath = Path.Combine(Application.streamingAssetsPath, L2TwoSidedMaterials.PropsIndexRelative);
        if (!File.Exists(indexPath))
        {
            Debug.LogError("[ActorMaterial] props index missing " + indexPath);
            return map;
        }
        string[] lines = File.ReadAllLines(indexPath);
        foreach (string wantRoot in new[] { "SysTextures", "Textures" })
        {
            for (int i = 1; i < lines.Length; i++)
            {
                // package  name  kind  group  root  resourcePath (Resources path without .txt)
                string[] cells = lines[i].Split('\t');
                if (cells.Length < 6 || !string.Equals(cells[4], wantRoot, StringComparison.Ordinal))
                    continue;
                if (map.ContainsKey(cells[1]))
                    continue;
                map[cells[1]] = Path.Combine(Application.dataPath, "Resources", cells[5] + ".txt");
            }
        }
        return map;
    }

    static int ParseAlphaRef(string propsPath, int fallback)
    {
        if (string.IsNullOrEmpty(propsPath) || !File.Exists(propsPath))
            return fallback;
        string txt = File.ReadAllText(propsPath);
        var m = Regex.Match(txt, @"^\s*AlphaRef\s*=\s*(\d+)", RegexOptions.Multiline);
        return m.Success ? int.Parse(m.Groups[1].Value) : fallback;
    }

    public static float CutoffFromProps(string materialName, IReadOnlyDictionary<string, string> propsByName)
    {
        string key = NormalizePropsKey(materialName);
        if (propsByName != null)
        {
            if (TryAnalyzeArmorUe2Props(key, propsByName, out int propsAlphaRef, out _))
                return L2ActorArmorMaterial.CutoffForAlphaRef(propsAlphaRef > 0 ? propsAlphaRef : 128);

            if (propsByName.TryGetValue(key, out string path))
            {
                int alphaRef = ParseAlphaRef(path, 128);
                return Mathf.Clamp01(alphaRef / 255f);
            }
        }

        if (L2ActorArmorMaterial.TryGetCutoutAlphaRef(key, out int tableAlphaRef)
            && L2ActorArmorMaterial.ArmorNeedsCutout(tableAlphaRef))
            return L2ActorArmorMaterial.CutoffForAlphaRef(tableAlphaRef);

        return DefaultCutoff;
    }

    /// <summary>
    /// Paperdoll armor/body must ship on <see cref="ActorShaderName"/> (see L2ActorRaceMaterials).
    /// </summary>
    /// <summary>
    /// Spawn-time cull for ActorModulate2X skins from retail UE2 Shader/Materials props or plain Texture flags.
    /// </summary>
    public static void BindSpawnActorCull(Material material, string qualifiedNpcgrpTexture = null)
    {
        if (material == null || material.shader == null)
            return;
        if (material.shader.name.IndexOf("ActorModulate2X", StringComparison.Ordinal) < 0)
            return;

        if (!TryResolveSpawnTwoSided(material, qualifiedNpcgrpTexture, out bool twoSided))
        {
            Debug.LogError("[L2ActorMaterial] missing retail TwoSided data for spawn skin material="
                + material.name
                + " npcgrpTexture="
                + (qualifiedNpcgrpTexture ?? "(none)")
                + "; expected Shader/Materials props or row in "
                + L2Ue2PlainTextureFlags.TableRelative);
            return;
        }

        L2TwoSidedMaterials.Apply(material, twoSided, material.name);
    }

    public static void BindSpawnActorCull(Material[] materials, string[] qualifiedNpcgrpTextures = null)
    {
        if (materials == null)
            return;
        for (int i = 0; i < materials.Length; i++)
        {
            string tex = qualifiedNpcgrpTextures != null && i < qualifiedNpcgrpTextures.Length
                ? qualifiedNpcgrpTextures[i]
                : null;
            BindSpawnActorCull(materials[i], tex);
        }
    }

    public static bool TryResolveSpawnTwoSided(Material material, string qualifiedNpcgrpTexture, out bool twoSided)
    {
        twoSided = false;
        if (!string.IsNullOrEmpty(qualifiedNpcgrpTexture))
        {
            string normalized = qualifiedNpcgrpTexture.Trim();
            if (normalized.StartsWith("[", StringComparison.Ordinal) && normalized.EndsWith("]", StringComparison.Ordinal))
                normalized = normalized.Substring(1, normalized.Length - 2);
            if (L2TwoSidedMaterials.TryResolve(normalized, out twoSided))
                return true;
            if (L2Ue2PlainTextureFlags.TryGetTwoSidedFromQualified(normalized, out twoSided))
                return true;
        }

        if (L2TwoSidedMaterials.TryResolve(material, out twoSided))
            return true;

        string stem = NormalizePropsKey(material.name);
        if (L2Ue2PlainTextureFlags.TryGetTwoSided("LineageMonstersTex", stem, out twoSided))
            return true;
        if (L2Ue2PlainTextureFlags.TryGetTwoSided("LineageMonstersTex2", stem, out twoSided))
            return true;
        if (L2Ue2PlainTextureFlags.TryGetTwoSided("LineageMonstersTex3", stem, out twoSided))
            return true;
        if (L2Ue2PlainTextureFlags.TryGetTwoSided("LineageNPCsTex", stem, out twoSided))
            return true;
        if (L2Ue2PlainTextureFlags.TryGetTwoSided("LineageNPCsTex2", stem, out twoSided))
            return true;

        return false;
    }

    public static void ValidatePaperdollActorMaterial(Material material, string meshContext)
    {
        if (material == null)
            return;

        string shaderName = material.shader != null ? material.shader.name : "(null)";
        if (shaderName.IndexOf("ActorModulate2X", StringComparison.Ordinal) >= 0)
            return;

        Texture tex = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
        string texName = tex != null ? tex.name : "(none)";
        Debug.LogError(
            "[L2ActorMaterial] paperdoll material="
            + material.name
            + " shader="
            + shaderName
            + " texture="
            + texName
            + " mesh="
            + (meshContext ?? "?")
            + " — expected "
            + ActorShaderName
            + "; run L2/Characters/Migrate Race Materials or scripts/migrate-paperdoll-envadd-to-modulate.py");
    }
}