#if UNITY_EDITOR
using UnityEditor;
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// One rule for world brushes, static meshes, and weapons: UE2 Shader.TwoSided is Cull Off,
/// anything else is Cull Back. TreatAsTwoSided is a lighting flag and never affects cull. Props are keyed by package + name, the same
/// way <see cref="L2Ue2MaterialChain"/> qualifies textures. A material with no props is
/// not guessed. Cross-package copies of one basename are different assets, not a clash to
/// drop. Unresolvable lookups fail loudly with the material id and every source path.
/// </summary>
public static class L2TwoSidedMaterials
{
    public const float CullOff = 0f;
    public const float CullBack = 2f;
    public const string PropsIndexRelative = "Data/Meta/Materials/ue2-props-index.tsv";

    // Only texture/systexture roots map folder name -> UE2 shader props package.
    // StaticMeshes/<meshPkg>/Materials/<mat>.mat stores the mesh package (e.g. GL_V_S),
    // not the texture package (e.g. gl_v_t) where Shader/<mat>.props.txt lives (#2615).
    static readonly string[] ResourceRoots =
    {
        "Data/Textures",
        "Data/SysTextures",
    };

    sealed class Source
    {
        public string Package;
        public string Name;
        public string Kind;
        public string Group;
        public string Root;
        public string ResourcePath;
        public string Body;
        public bool Flag;

        public string FilePath =>
            string.IsNullOrEmpty(ResourcePath) ? ResourcePath : ResourcePath + ".txt";
    }

    static List<Source> _sources;
    static Dictionary<string, List<Source>> _byName;
    static Dictionary<string, string> _uniqueProps;
    static Dictionary<string, bool> _agreedFlag;
    static Dictionary<string, Dictionary<string, string>> _propsByPackage;
    static Dictionary<string, IReadOnlyDictionary<string, string>> _propsForPackageCache;
    static Dictionary<string, ShaderShortNameEntry> _shaderShortNameIndex;
    static Dictionary<string, string> _opacityShaderByBareTexture;
    static readonly HashSet<string> _logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> _loggedAmbiguousOpacityShader =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    static readonly Regex BareSlotTextureRef = new Regex(
        @"^(Diffuse|Opacity) = Texture'(?:[^'.]+\.)*([^'.]+)'",
        RegexOptions.Multiline | RegexOptions.Compiled);

    sealed class ShaderShortNameEntry
    {
        public Source Unique;
        public int MatchCount;
    }

    public static float CullFor(bool twoSided) => twoSided ? CullOff : CullBack;

    /// <summary>
    /// Bodies keyed by short name for names that belong to a single package.
    /// Cross-package short names are omitted; use <see cref="TryGetChainProps"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Props
    {
        get
        {
            EnsureLoaded();
            return _uniqueProps;
        }
    }

    public static void EnsureLoaded()
    {
        if (_sources != null)
            return;
        _sources = new List<Source>();
        _byName = new Dictionary<string, List<Source>>(StringComparer.OrdinalIgnoreCase);
        _uniqueProps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _agreedFlag = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        _propsByPackage = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        string indexPath = Path.Combine(Application.streamingAssetsPath, PropsIndexRelative);
        if (!File.Exists(indexPath))
        {
            Debug.LogError("[TwoSided] props index missing " + indexPath);
            return;
        }

        var raw = new List<Source>();
        string[] lines = File.ReadAllLines(indexPath);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line))
                continue;
            if (i == 0 && line.StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 6 || cells[0].Length == 0 || cells[1].Length == 0 || cells[5].Length == 0)
            {
                Debug.LogError("[TwoSided] props index line " + (i + 1) + " unparseable in " + indexPath);
                continue;
            }
            var source = new Source
            {
                Package = cells[0],
                Name = cells[1],
                Kind = cells[2],
                Group = cells[3],
                Root = cells[4],
                ResourcePath = cells[5],
            };
            if (!TryLoadPropsText(source.ResourcePath, out string propsBody))
            {
                Debug.LogError("[TwoSided] material " + source.Name + " props missing at "
                    + source.FilePath + " (package " + source.Package + ")");
                continue;
            }
            source.Body = propsBody;
            source.Flag = Flag(source.Body);
            raw.Add(source);
        }

        LoadSources(raw);
        BuildIndexes();
    }

    /// <summary>Drop cached props-chain views after index rebuild or EditMode mutation of <c>_sources</c>.</summary>
    public static void InvalidateDerivedCaches()
    {
        _propsForPackageCache?.Clear();
        _shaderShortNameIndex = null;
        _opacityShaderByBareTexture = null;
        if (_sources != null)
            RebuildPropsRefCatalog();
    }

    static void LoadSources(List<Source> raw)
    {
        var byRowKey = new Dictionary<string, Source>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < raw.Count; i++)
        {
            Source source = raw[i];
            string rowKey = source.Package + "\0" + source.Kind + "\0" + source.Group + "\0" + source.Name;
            if (byRowKey.TryGetValue(rowKey, out Source prior))
            {
                throw new InvalidDataException("[TwoSided] duplicate props index row "
                    + source.Package + "\t" + source.Name + "\t" + source.Kind + "\t" + source.Group
                    + " in " + PropsIndexRelative + ": " + prior.FilePath + " and " + source.FilePath);
            }
            byRowKey.Add(rowKey, source);
            _sources.Add(source);
        }
    }

    static bool IsChainCatalogKind(string kind)
    {
        if (string.Equals(kind, "StaticMesh", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(kind, "Materials", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    static void BuildIndexes()
    {
        InvalidateDerivedCaches();
        if (_propsForPackageCache == null)
            _propsForPackageCache = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < _sources.Count; i++)
        {
            Source source = _sources[i];
            if (!_byName.TryGetValue(source.Name, out List<Source> list))
            {
                list = new List<Source>();
                _byName.Add(source.Name, list);
            }
            list.Add(source);

            if (IsChainCatalogKind(source.Kind))
            {
                if (!_propsByPackage.TryGetValue(source.Package, out Dictionary<string, string> byName))
                {
                    byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    _propsByPackage.Add(source.Package, byName);
                }
                if (!byName.ContainsKey(source.Name))
                    byName.Add(source.Name, source.Body);
                AddQualifiedChainKey(byName, source);
            }
        }

        foreach (KeyValuePair<string, List<Source>> pair in _byName)
        {
            List<Source> list = pair.Value;
            if (list.Count == 1)
            {
                if (IsChainCatalogKind(list[0].Kind))
                {
                    _uniqueProps[pair.Key] = list[0].Body;
                    _agreedFlag[pair.Key] = list[0].Flag;
                }
                continue;
            }
            bool agreed = true;
            bool flag = list[0].Flag;
            for (int i = 1; i < list.Count; i++)
            {
                if (list[i].Flag != flag)
                {
                    agreed = false;
                    break;
                }
            }
            if (agreed)
                _agreedFlag[pair.Key] = flag;
        }

        BuildShaderShortNameIndex();
        BuildBareTextureOpacityShaderIndex();
        RebuildPropsRefCatalog();
    }

    /// <summary>
    /// Retail static meshes often reference a plain <c>Texture'</c> while the package also
    /// authors a <c>Shader</c> with the same texture on Diffuse and Opacity (OB_Normal blend).
    /// </summary>
    public static bool TryGetOpacityShaderForBareTexture(
        string package,
        string textureShortName,
        out string shaderName)
    {
        EnsureLoaded();
        shaderName = null;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(textureShortName))
            return false;
        string key = package.ToLowerInvariant() + "\0" + textureShortName.ToLowerInvariant();
        return _opacityShaderByBareTexture != null
            && _opacityShaderByBareTexture.TryGetValue(key, out shaderName);
    }

    static void BuildBareTextureOpacityShaderIndex()
    {
        _opacityShaderByBareTexture = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_sources == null)
            return;
        var tentative = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _sources.Count; i++)
        {
            Source source = _sources[i];
            if (!IsChainCatalogKind(source.Kind) || string.IsNullOrEmpty(source.Body))
                continue;
            string diffuse = null;
            string opacity = null;
            foreach (Match m in BareSlotTextureRef.Matches(source.Body))
            {
                string slot = m.Groups[1].Value;
                string tex = m.Groups[2].Value;
                if (string.Equals(slot, "Diffuse", StringComparison.Ordinal))
                    diffuse = tex;
                else if (string.Equals(slot, "Opacity", StringComparison.Ordinal))
                    opacity = tex;
            }
            if (string.IsNullOrEmpty(diffuse) || string.IsNullOrEmpty(opacity)
                || !string.Equals(diffuse, opacity, StringComparison.OrdinalIgnoreCase))
                continue;
            string key = source.Package.ToLowerInvariant() + "\0" + diffuse.ToLowerInvariant();
            if (tentative.TryGetValue(key, out string prior)
                && !string.Equals(prior, source.Name, StringComparison.OrdinalIgnoreCase))
            {
                if (_loggedAmbiguousOpacityShader.Add(key))
                {
                    Debug.LogError("[TwoSided] bare texture " + source.Package + "." + diffuse
                        + " maps to multiple Opacity Shaders (" + prior + ", " + source.Name
                        + "); bare Texture slots will not upgrade.");
                }
                _opacityShaderByBareTexture.Remove(key);
                continue;
            }
            tentative[key] = source.Name;
            _opacityShaderByBareTexture[key] = source.Name;
        }
    }

    static void RebuildPropsRefCatalog()
    {
        var rows = new List<L2Ue2PropsRefCatalog.IndexRow>(_sources.Count);
        for (int i = 0; i < _sources.Count; i++)
        {
            Source source = _sources[i];
            rows.Add(new L2Ue2PropsRefCatalog.IndexRow
            {
                Package = source.Package,
                Name = source.Name,
                Group = source.Group,
                IsChainKind = IsChainCatalogKind(source.Kind),
            });
        }
        L2Ue2PropsRefCatalog.Rebuild(rows);
    }

    static void EnsureShaderShortNameIndex()
    {
        if (_shaderShortNameIndex != null)
            return;
        BuildShaderShortNameIndex();
    }

    static void BuildShaderShortNameIndex()
    {
        _shaderShortNameIndex = new Dictionary<string, ShaderShortNameEntry>(StringComparer.OrdinalIgnoreCase);
        if (_sources == null)
            return;
        for (int i = 0; i < _sources.Count; i++)
        {
            Source row = _sources[i];
            if (!IsChainCatalogKind(row.Kind))
                continue;
            if (string.IsNullOrEmpty(row.Name))
                continue;
            if (!_shaderShortNameIndex.TryGetValue(row.Name, out ShaderShortNameEntry entry))
            {
                entry = new ShaderShortNameEntry();
                _shaderShortNameIndex.Add(row.Name, entry);
            }
            entry.MatchCount++;
            if (entry.MatchCount == 1)
                entry.Unique = row;
            else
                entry.Unique = null;
        }
    }

    public static bool TryGetProps(string materialName, out string body)
    {
        EnsureLoaded();
        body = null;
        string key = ShortKey(materialName);
        if (string.IsNullOrEmpty(key))
            return false;
        return _uniqueProps.TryGetValue(key, out body);
    }

    /// <summary>
    /// Props body scoped to one package: the entry named <paramref name="name"/> in
    /// <paramref name="package"/>, package-scoped like the runtime chain. Used by the
    /// BSP bake for Shader-object references (Oren_DEV_T.Iron_net_1), where the short
    /// name alone could collide across packages. False when the package has no such
    /// entry; never falls back to another package.
    /// </summary>
    public static bool TryGetPackageProps(string package, string name, out string body)
    {
        EnsureLoaded();
        body = null;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(name))
            return false;
        if (!_propsByPackage.TryGetValue(package, out Dictionary<string, string> byName))
            return false;
        return byName.TryGetValue(name, out body);
    }

    /// <summary>
    /// Chain props for a texture package and material name (Shnok/2 / BSP shader placement).
    /// </summary>
    public static bool TryGetPackageChainProps(
        string package,
        string materialName,
        out IReadOnlyDictionary<string, string> props)
    {
        EnsureLoaded();
        props = null;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
            return false;
        if (!TryGetPackageProps(package, materialName, out _))
            return false;
        props = PropsForPackage(package);
        return true;
    }

    /// <summary>Committed props TextAsset path under Assets/Resources for a ue2-props-index row.</summary>
    public static string RequireShaderPropsAssetPath(string package, string materialName)
    {
        EnsureLoaded();
        string id = package + "." + materialName;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
        {
            throw new InvalidDataException("[TwoSided] material " + id
                + " empty package or name; expected row in " + PropsIndexRelative);
        }
        if (!TryGetSource(package, materialName, out Source source))
        {
            throw new InvalidDataException("[TwoSided] material " + id
                + " missing from " + PropsIndexRelative
                + "; expected package\\t" + materialName + "\\tShader\\t...\\tData/Textures/" + package
                + "/Shader/" + materialName + ".props");
        }
        string assetPath = "Assets/Resources/" + source.ResourcePath + ".txt";
        if (!File.Exists(assetPath))
        {
            throw new InvalidDataException("[TwoSided] material " + id + " props file missing at " + assetPath
                + " (index " + PropsIndexRelative + " resourcePath " + source.ResourcePath + ")");
        }
        return assetPath;
    }

    public static IReadOnlyDictionary<string, string> RequirePackageChainProps(string package, string materialName)
    {
        if (!TryGetPackageChainProps(package, materialName, out IReadOnlyDictionary<string, string> props))
        {
            string id = package + "." + materialName;
            throw new InvalidDataException("[TwoSided] material " + id + " has no chain props in "
                + PropsIndexRelative + "; RequireShaderPropsAssetPath must succeed first");
        }
        return props;
    }

    /// <summary>Package from <see cref="PropsIndexRelative"/> Shader rows only (no material-path heuristic).</summary>
    public static bool TryGetPropsIndexPackage(Material material, string shaderMaterialName, out string package)
    {
        package = null;
        if (string.IsNullOrEmpty(shaderMaterialName))
            return false;
        EnsureLoaded();
        string shortName = ShortKey(shaderMaterialName);
        if (string.IsNullOrEmpty(shortName))
            return false;

        string statedPackage = L2Ue2MaterialChain.PackageName(shaderMaterialName);
        if (string.IsNullOrEmpty(statedPackage) && material != null)
            statedPackage = L2Ue2MaterialChain.PackageName(BaseName(material.name));
        if (!string.IsNullOrEmpty(statedPackage)
            && TryGetSource(statedPackage, shortName, out Source stated)
            && IsChainCatalogKind(stated.Kind))
        {
            package = stated.Package;
            return true;
        }

        EnsureShaderShortNameIndex();
        if (!_shaderShortNameIndex.TryGetValue(shortName, out ShaderShortNameEntry entry)
            || entry.MatchCount != 1
            || entry.Unique == null)
        {
            return false;
        }
        package = entry.Unique.Package;
        return true;
    }

    /// <summary>Props texture package from <see cref="PropsIndexRelative"/> only (Editor + runtime).</summary>
    public static string RequirePropsPackage(Material material, string shaderMaterialName)
    {
        if (material == null)
        {
            throw new InvalidDataException("[TwoSided] material "
                + (shaderMaterialName ?? "<null>")
                + " RequirePropsPackage needs Material asset");
        }
        string id = shaderMaterialName ?? material.name ?? "<null>";
        if (!TryGetPropsIndexPackage(material, shaderMaterialName, out string package))
        {
            throw new InvalidDataException("[TwoSided] material " + id
                + " has no row in " + PropsIndexRelative
                + "; expected package\\t" + shaderMaterialName + "\\tShader\\t... in index");
        }
        return package;
    }

    /// <summary>
    /// Package-scoped chain bodies for <paramref name="material"/>, including
    /// globally unique short names from other packages so in-package refs resolve.
    /// </summary>
    public static bool TryGetChainProps(Material material, out string materialName, out IReadOnlyDictionary<string, string> props)
    {
        return TryGetChainProps(material, out materialName, out _, out props);
    }

    public static bool TryGetChainProps(
        Material material,
        out string materialName,
        out string package,
        out IReadOnlyDictionary<string, string> props)
    {
        materialName = null;
        package = null;
        props = null;
        if (material == null || !TrySelectSource(material, out Source source, out _))
            return false;
        materialName = source.Name;
        package = source.Package;
        props = PropsForPackage(source.Package);
        return true;
    }

    /// <summary>
    /// Shaders whose face culling is baked in and not exposed as a material property. Both are two-sided:
    /// <c>L2/World/FlameAdd</c> has a hard <c>Cull Off</c>; the L2Grass Shader Graph has
    /// <c>m_RenderFace: 0</c> (Both) and <c>m_AllowMaterialOverride: false</c>, so no <c>_Cull</c> is generated.
    /// An original TwoSided material is already honored by them; an original one-sided material is not.
    /// </summary>
    static readonly HashSet<string> BakedTwoSidedShaders = new HashSet<string>(StringComparer.Ordinal)
    {
        "L2/World/FlameAdd",
        "Shader Graphs/L2Grass",
    };

    /// <summary>Invisible collision shells (<c>ColorMask 0</c>); no <c>_Cull</c> — UE2 TwoSided is irrelevant to visible rendering.</summary>
    static readonly HashSet<string> CollisionOnlyShaders = new HashSet<string>(StringComparer.Ordinal)
    {
        "L2/World/CollisionOnly",
    };

    /// <summary>
    /// Writes the cull mode from the original flag: <c>_Cull</c>, or <c>_TwoSided</c> on URP SpeedTree8
    /// (<c>[Enum(No,2,Yes,0)] _TwoSided</c>, same 0 = Off / 2 = Back values; the shader uses <c>Cull [_TwoSided]</c>).
    /// Shaders with a baked two-sided face are honored without a write when the original is TwoSided.
    /// Any other shader without a cull property logs once per material and shader.
    /// </summary>
    public static bool Apply(Material material, bool twoSided, string materialName)
    {
        if (material == null)
            return false;
        string name = string.IsNullOrEmpty(materialName) ? BaseName(material.name) : materialName;
        string cullProperty = material.HasProperty("_Cull") ? "_Cull"
            : material.HasProperty("_TwoSided") ? "_TwoSided"
            : null;
        if (cullProperty == null)
        {
            string shader = ShaderName(material);
            if (BakedTwoSidedShaders.Contains(shader))
            {
                if (twoSided)
                    return true;
                LogOnce("baked:" + name + "@" + shader, "[TwoSided] material " + name + " shader \"" + shader
                    + "\" is baked two-sided; original one-sided (Cull Back) cannot be honored");
                return false;
            }
            if (CollisionOnlyShaders.Contains(shader))
                return true;
            if (twoSided)
            {
                LogOnce("nocull:" + name + "@" + shader, "[TwoSided] material " + name + " shader \"" + shader
                    + "\" has no _Cull; original TwoSided cannot be honored");
            }
            return false;
        }
        material.SetFloat(cullProperty, CullFor(twoSided));
        material.doubleSidedGI = twoSided;
        return true;
    }

    /// <summary>
    /// Applies the original flag when the material is an L2 shader-chain material and
    /// its props can be resolved. A Unity built-in / URP material, or an L2 texture
    /// import that was never a UE2 Shader / FinalBlend chain, is not "missing L2 props".
    /// A real chain material without props, or a basename that cannot be qualified to
    /// one package, logs the material id and the expected or conflicting source paths.
    /// </summary>
    public static void BindSharedMaterial(Material material, bool logIfPropsMissing, string context)
    {
        if (material == null)
            return;
        if (!IsL2ShaderChainMaterial(material, out string name))
            return;
        bool resolved;
        bool twoSided;
        string resolvedName;
        string error;
        bool unresolvable;
        try
        {
            resolved = TryResolve(material, out twoSided, out resolvedName, out error, out unresolvable);
        }
        catch (Exception e) when (e is InvalidOperationException || e is InvalidDataException)
        {
            // One material whose UE2 chain cannot be evaluated must not abort the
            // tile bind (sway, lobby env, Game preload). Report it and leave its cull as imported.
            Debug.LogError("[TwoSided] material " + name + " at " + MaterialAssetPath(material)
                + " UE2 chain evaluation failed: " + e.Message
                + (string.IsNullOrEmpty(context) ? "" : " (" + context + ")"));
            return;
        }
        if (resolved)
        {
            Apply(material, twoSided, resolvedName);
            return;
        }
        if (unresolvable || logIfPropsMissing)
        {
            string message = error;
            if (string.IsNullOrEmpty(message))
                message = MissingMessage(name, context);
            else if (!string.IsNullOrEmpty(context))
                message = message + " (" + context + ")";
            LogOnce("resolve:" + name + ":" + context, message);
        }
    }

    /// <summary>Original Shader.TwoSided (cull), including a shader referenced by a FinalBlend.</summary>
    public static bool TryResolve(string materialName, out bool twoSided)
    {
        EnsureLoaded();
        twoSided = false;
        string key = ShortKey(materialName);
        if (string.IsNullOrEmpty(key))
            return false;
        string package = L2Ue2MaterialChain.PackageName(BaseName(materialName));
        if (!string.IsNullOrEmpty(package) && TryGetSource(package, key, out Source packaged))
        {
            twoSided = EvaluateFlag(packaged);
            return true;
        }
        if (_byName.TryGetValue(key, out List<Source> list) && list.Count == 1)
        {
            twoSided = EvaluateFlag(list[0]);
            return true;
        }
        return _agreedFlag.TryGetValue(key, out twoSided);
    }

    public static bool TryResolve(Material material, out bool twoSided)
    {
        return TryResolve(material, out twoSided, out _, out _, out _);
    }

    static bool TryResolve(Material material, out bool twoSided, out string resolvedName, out string error, out bool unresolvable)
    {
        twoSided = false;
        resolvedName = null;
        error = null;
        unresolvable = false;
        if (material == null)
            return false;
        EnsureLoaded();
        string name = BaseName(material.name);
        string key = ShortKey(name);
        if (TrySelectSource(material, out Source source, out error))
        {
            twoSided = EvaluateFlag(source);
            resolvedName = source.Name;
            error = null;
            return true;
        }
        // A stated package that has no props must not fall back to another package.
        if (!string.IsNullOrEmpty(error) && L2Ue2MaterialChain.PackageName(name) != null)
            return false;
        if (string.IsNullOrEmpty(L2Ue2MaterialChain.PackageName(name))
            && string.IsNullOrEmpty(PackageFromMaterialAsset(material))
            && _agreedFlag.TryGetValue(key, out twoSided))
        {
            resolvedName = key;
            error = null;
            return true;
        }
        if (_byName.TryGetValue(key, out List<Source> clash) && clash.Count > 1 && !_agreedFlag.ContainsKey(key))
        {
            unresolvable = true;
            error = "[TwoSided] material " + key + " unresolvable; TwoSided flag disagrees across packages: "
                + FormatSources(clash);
            return false;
        }
        error = string.IsNullOrEmpty(error) ? MissingMessage(name, null) : error;
        return false;
    }

    public static void BindHierarchy(GameObject root, bool logIfPropsMissing, string context)
    {
        if (root == null)
            return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;
            Material[] mats = renderer.sharedMaterials;
            if (mats == null)
                continue;
            for (int m = 0; m < mats.Length; m++)
                BindSharedMaterial(mats[m], logIfPropsMissing, context);
        }
    }

    static string MaterialAssetPath(Material material)
    {
#if UNITY_EDITOR
        string path = AssetDatabase.GetAssetPath(material);
        if (!string.IsNullOrEmpty(path))
            return path;
#endif
        return "<runtime material>";
    }

    public static string BaseName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;
        const string suffix = " (Instance)";
        if (name.EndsWith(suffix, StringComparison.Ordinal))
            return name.Substring(0, name.Length - suffix.Length);
        return name;
    }

    static bool TrySelectSource(Material material, out Source source, out string error)
    {
        source = null;
        error = null;
        EnsureLoaded();
#if UNITY_EDITOR
        string assetPath = AssetDatabase.GetAssetPath(material);
        if (!L2StaticMeshCommittedMatBinding.TryGetShaderMaterialName(material, assetPath, out string shaderMaterialName))
            shaderMaterialName = BaseName(material.name);
#else
        string shaderMaterialName = BaseName(material.name);
#endif
        string name = shaderMaterialName;
        string key = ShortKey(name);
        if (string.IsNullOrEmpty(key))
            return false;

        List<Source> candidates = null;
        string package = L2Ue2MaterialChain.PackageName(name);
        if (string.IsNullOrEmpty(package))
            package = PackageFromMaterialAsset(material);
        if (!string.IsNullOrEmpty(package))
        {
            if (TryGetSource(package, key, out source))
                return true;
            error = "[TwoSided] material " + name + " package " + package
                + " has no " + key + ".props.txt under Data/Textures, Data/SysTextures, or Data/StaticMeshes";
            return false;
        }

        if (!_byName.TryGetValue(key, out candidates) || candidates.Count == 0)
            return false;
        if (candidates.Count == 1)
        {
            source = candidates[0];
            return true;
        }

        string texture = CurrentTextureName(material);
        if (!string.IsNullOrEmpty(texture))
        {
            string texKey = L2Ue2MaterialChain.ShortName(texture);
            Source matched = null;
            int matches = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!BodyReferences(candidates[i].Body, texKey))
                    continue;
                matches++;
                if (matched == null)
                    matched = candidates[i];
            }
            if (matches == 1)
            {
                source = matched;
                return true;
            }
        }
        return false;
    }

    static bool TryGetSource(string package, string name, out Source source)
    {
        source = null;
        if (!_byName.TryGetValue(name, out List<Source> list))
            return false;
        Source found = null;
        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (!string.Equals(list[i].Package, package, StringComparison.OrdinalIgnoreCase))
                continue;
            count++;
            if (found == null)
                found = list[i];
        }
        if (count == 0)
            return false;
        if (count == 1)
        {
            source = found;
            return true;
        }
        var clash = new List<Source>(count);
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i].Package, package, StringComparison.OrdinalIgnoreCase))
                clash.Add(list[i]);
        }
        throw new InvalidDataException("[TwoSided] material " + package + "." + name
            + " is ambiguous in " + PropsIndexRelative + ": " + FormatSources(clash.Count > 0 ? clash : list));
    }

    static bool EvaluateFlag(Source source)
    {
        // ue2-props-index StaticMesh / Materials rows name mesh assets, not Shader objects.
        if (!IsChainCatalogKind(source.Kind))
            return source.Flag;
        IReadOnlyDictionary<string, string> props = PropsForPackage(source.Package);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(source.Package, source.Name, props);
        return eval.TwoSided;
    }

    static IReadOnlyDictionary<string, string> PropsForPackage(string package)
    {
        if (string.IsNullOrEmpty(package) || !_propsByPackage.TryGetValue(package, out Dictionary<string, string> own))
            return _uniqueProps;

        if (_propsForPackageCache == null)
            _propsForPackageCache = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (_propsForPackageCache.TryGetValue(package, out IReadOnlyDictionary<string, string> cached))
            return cached;

        var combined = new Dictionary<string, string>(own, StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> pair in _uniqueProps)
        {
            if (!combined.ContainsKey(pair.Key))
                combined.Add(pair.Key, pair.Value);
        }
        for (int i = 0; i < _sources.Count; i++)
            AddQualifiedChainKey(combined, _sources[i]);
        _propsForPackageCache[package] = combined;
        return combined;
    }

    static void AddQualifiedChainKey(Dictionary<string, string> byKey, Source source)
    {
        if (!IsChainCatalogKind(source.Kind))
            return;
        if (string.IsNullOrEmpty(source.Group))
            PutChainKey(byKey, source.Package + "." + source.Name, source);
        else
            PutChainKey(byKey, source.Package + "." + source.Group + "." + source.Name, source);
    }

    static void PutChainKey(Dictionary<string, string> byKey, string key, Source source)
    {
        if (byKey.TryGetValue(key, out string prior) && !string.Equals(prior, source.Body, StringComparison.Ordinal))
        {
            throw new InvalidDataException("[TwoSided] chain key " + key + " is ambiguous in "
                + PropsIndexRelative + ": " + source.FilePath + " conflicts with an earlier row");
        }
        byKey[key] = source.Body;
    }

    /// <summary>
    /// A material is an L2 shader-chain material when its name is in the committed
    /// props catalog, or when it already uses the UE2 chain shader. A built-in / URP
    /// material, or an L2 texture import that has no Shader / FinalBlend props, is not.
    /// </summary>
    public static bool IsL2ShaderChainMaterial(Material material, out string materialName)
    {
        materialName = null;
        if (material == null)
            return false;
        EnsureLoaded();
        materialName = BaseName(material.name);
        if (string.IsNullOrEmpty(materialName))
            return false;
        string key = ShortKey(materialName);
        if (_byName.ContainsKey(key))
            return true;
        string package = L2Ue2MaterialChain.PackageName(materialName);
        if (!string.IsNullOrEmpty(package) && TryGetSource(package, key, out _))
            return true;
        return string.Equals(ShaderName(material), L2Ue2MaterialChain.ChainShaderName, StringComparison.Ordinal);
    }

    static string MissingMessage(string materialName, string context)
    {
        string key = ShortKey(materialName);
        string message = "[TwoSided] material " + (string.IsNullOrEmpty(key) ? materialName : key)
            + " props missing; original TwoSided flag unknown; expected " + key
            + ".props.txt under Data/Textures, Data/SysTextures, or Data/StaticMeshes";
        if (!string.IsNullOrEmpty(context))
            message += " (" + context + ")";
        return message;
    }

    static string FormatSources(List<Source> list)
    {
        var parts = new List<string>(list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            Source source = list[i];
            parts.Add(source.FilePath + " TwoSided=" + (source.Flag ? "true" : "false"));
        }
        parts.Sort(System.StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", parts);
    }

    /// <summary>
    /// UE2 exports include StaticMesh props whose basename starts with '.' (e.g. <c>.w_rock_01</c>).
    /// Unity's <see cref="Resources.Load"/> skips those TextAssets; fall back to the committed file on disk.
    /// </summary>
    static bool TryLoadPropsText(string resourcePath, out string body)
    {
        body = null;
        if (string.IsNullOrEmpty(resourcePath))
            return false;
        TextAsset asset = Resources.Load<TextAsset>(resourcePath);
        if (asset != null)
        {
            body = asset.text;
            return true;
        }
#if UNITY_EDITOR
        string assetPath = "Assets/Resources/" + resourcePath.Replace('\\', '/') + ".txt";
        asset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
        if (asset != null)
        {
            body = asset.text;
            return true;
        }
#endif
        string diskPath = Path.Combine(Application.dataPath, "Resources", resourcePath + ".txt");
        if (File.Exists(diskPath))
        {
            body = File.ReadAllText(diskPath);
            return true;
        }
        return false;
    }

    static string ShortKey(string materialName)
    {
        string name = BaseName(materialName);
        if (string.IsNullOrEmpty(name))
            return name;
        return L2Ue2MaterialChain.ShortName(name);
    }

    static string PackageFromMaterialAsset(Material material)
    {
#if UNITY_EDITOR
        if (material == null)
            return null;
        return PackageFromDataPath(AssetDatabase.GetAssetPath(material));
#else
        return null;
#endif
    }

    internal static string PackageFromDataPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        for (int r = 0; r < ResourceRoots.Length; r++)
        {
            string root = ResourceRoots[r];
            int idx = path.IndexOf(root, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                continue;
            int start = idx + root.Length;
            if (start < path.Length && (path[start] == '/' || path[start] == '\\'))
                start++;
            if (start >= path.Length)
                return null;
            int end = start;
            while (end < path.Length && path[end] != '/' && path[end] != '\\')
                end++;
            if (end <= start)
                return null;
            return path.Substring(start, end - start);
        }
        return null;
    }

    static string CurrentTextureName(Material material)
    {
        if (material == null)
            return null;
        Texture tex = material.mainTexture;
        if (tex == null && material.HasProperty("_MainTex"))
            tex = material.GetTexture("_MainTex");
        if (tex == null && material.HasProperty("_BaseMap"))
            tex = material.GetTexture("_BaseMap");
        return tex != null ? tex.name : null;
    }

    static bool BodyReferences(string body, string shortName)
    {
        if (string.IsNullOrEmpty(body) || string.IsNullOrEmpty(shortName))
            return false;
        foreach (Match match in ObjRefRe.Matches(body))
        {
            if (string.Equals(L2Ue2MaterialChain.ShortName(match.Groups[1].Value), shortName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static readonly Regex ObjRefRe = new Regex(
        @"[A-Za-z_][A-Za-z0-9_]*'([^']+)'",
        RegexOptions.Compiled);

    static bool Flag(string body)
    {
        if (string.IsNullOrEmpty(body))
            return false;
        return Regex.IsMatch(body, @"^\s*TwoSided\s*=\s*true", RegexOptions.Multiline);
    }

    static void LogOnce(string key, string message)
    {
        if (_logged.Add(key))
            Debug.LogError(message);
    }

    static string ShaderName(Material material)
    {
        if (material.shader == null)
            return "null";
        return material.shader.name;
    }
}
