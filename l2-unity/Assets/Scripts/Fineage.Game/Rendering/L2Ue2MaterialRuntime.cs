using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Drives every world material that has a committed UE2 props chain.
/// Replaces the per-statue <c>L2VillageStatuePanner</c>: pan / oscillate come from the op.
/// </summary>
public sealed class L2Ue2MaterialRuntime : MonoBehaviour
{
    const string IndexRelative = "Data/Meta/Materials/ue2-texture-index.tsv";

    struct Driven
    {
        public Material Material;
        public L2Ue2MaterialChain.Eval Eval;
    }

    static readonly Dictionary<int, Material> s_instances = new Dictionary<int, Material>();
    static readonly Dictionary<int, Material> s_sourceByOwned = new Dictionary<int, Material>();

    readonly List<string> _names = new List<string>();
    readonly List<string> _packages = new List<string>();
    readonly List<string> _paths = new List<string>();
    readonly Dictionary<string, Texture> _loaded = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, L2Ue2MaterialChain.Eval> _evalByName =
        new Dictionary<string, L2Ue2MaterialChain.Eval>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _chainMiss = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string _resolvingMaterial;
    Driven[] _driven = Array.Empty<Driven>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        s_instances.Clear();
        s_sourceByOwned.Clear();
    }

    /// <summary>
    /// Baked map binds (e.g. additive l2_lobby) call <see cref="RebuildHierarchyAll"/> before
    /// <see cref="World"/> or the login camera add this component; ensure one exists first.
    /// </summary>
    public static void EnsureOn(GameObject host)
    {
        if (host == null)
            return;
        if (host.GetComponent<L2Ue2MaterialRuntime>() != null)
            return;
        if (FindObjectsByType<L2Ue2MaterialRuntime>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length > 0)
            return;
        host.AddComponent<L2Ue2MaterialRuntime>();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Rebuild();
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Rebuild();

    /// <summary>Re-scan renderers after additive map loads (login lobby, zone tiles).</summary>
    public static void RebuildAll()
    {
        L2Ue2MaterialRuntime[] runtimes = FindObjectsByType<L2Ue2MaterialRuntime>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (runtimes.Length == 0)
        {
            Debug.LogError("[Ue2Material] RebuildAll: no L2Ue2MaterialRuntime in the scene");
            return;
        }
        for (int i = 0; i < runtimes.Length; i++)
        {
            if (runtimes[i] != null)
                runtimes[i].Rebuild();
        }
    }

    /// <summary>
    /// Upgrades UE2-chain materials on renderers under <paramref name="root"/> only (streamed
    /// <c>StaticMeshes.prefab</c> roots). Merges new driven slots into the existing Update list.
    /// </summary>
    public static void RebuildHierarchyAll(GameObject root)
    {
        if (root == null)
            return;
        L2Ue2MaterialRuntime[] runtimes = FindObjectsByType<L2Ue2MaterialRuntime>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (runtimes.Length == 0)
        {
            Debug.LogError("[Ue2Material] RebuildHierarchyAll: no L2Ue2MaterialRuntime in the scene (tile "
                + root.name + ")");
            return;
        }
        for (int i = 0; i < runtimes.Length; i++)
        {
            if (runtimes[i] != null)
                runtimes[i].RebuildHierarchy(root);
        }
    }

    void Update()
    {
        if (_driven.Length == 0)
            return;
        float time = Time.time;
        for (int i = 0; i < _driven.Length; i++)
        {
            if (_driven[i].Material == null)
                continue;
            L2Ue2MaterialApply.ApplyUv(_driven[i].Material, _driven[i].Eval, time);
        }
    }

    public void Rebuild() => RebuildCore(null, replaceDrivenList: true);

    public void RebuildHierarchy(GameObject root) => RebuildCore(root, replaceDrivenList: false);

    void RebuildCore(GameObject rootsOnly, bool replaceDrivenList)
    {
        EnsureIndex();
        var driven = replaceDrivenList
            ? new List<Driven>()
            : new List<Driven>(_driven);
        var seen = new HashSet<int>();
        for (int d = 0; d < driven.Count; d++)
            seen.Add(driven[d].Material.GetInstanceID());
        // Once per Rebuild pass per unique source material: login scans ~1500 renderers but
        // only a handful of distinct UE2 chains; re-running Apply on every slot caused the
        // ~2s ReLogin freeze (#2801). Do not "optimize" back to per-renderer Apply.
        var appliedThisPass = new HashSet<int>();
        Renderer[] renderers = rootsOnly != null
            ? rootsOnly.GetComponentsInChildren<Renderer>(true)
            : FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
            ProcessRenderer(renderers[i], driven, seen, appliedThisPass);
        _driven = driven.ToArray();
    }

    void ProcessRenderer(
        Renderer renderer,
        List<Driven> driven,
        HashSet<int> seen,
        HashSet<int> appliedThisPass)
    {
        if (renderer == null)
            return;
        Material[] mats = renderer.sharedMaterials;
        if (mats == null)
            return;
        bool dirty = false;
        string meshTexturePackage = null;
        if (L2StaticMeshMaterialRole.TryGetTexturePackageForMeshRef(
                L2StaticMeshActorRef.GetMeshRef(renderer.gameObject),
                out string hinted))
            meshTexturePackage = hinted;

        for (int m = 0; m < mats.Length; m++)
        {
            Material current = mats[m];
            if (current == null)
                continue;
            Material source = current;
            if (s_sourceByOwned.TryGetValue(current.GetInstanceID(), out Material orig) && orig != null)
                source = orig;
            string name = BaseName(source.name);
            string shaderName = source.shader != null ? source.shader.name : null;
            if (!L2Ue2MaterialChain.CanUpgradeShader(shaderName))
                continue;
            L2Ue2MaterialChain.Eval eval;
            string propsPackage;
            if (!TryGetPackageChain(source, name, meshTexturePackage, out propsPackage,
                    out IReadOnlyDictionary<string, string> chainProps))
            {
                if (TryResolveBareWorldEval(name, meshTexturePackage, out propsPackage, out eval))
                {
                    if (TryUpgradeEvalOnSlot(
                            source, current, name, propsPackage, eval, mats, m,
                            driven, seen, appliedThisPass, ref dirty))
                        continue;
                }
                if (L2TwoSidedMaterials.TryResolve(source, out bool sided))
                    L2TwoSidedMaterials.Apply(source, sided, name);
                continue;
            }

            string evalKey = EvalCacheKey(propsPackage, name);
            if (!_evalByName.TryGetValue(evalKey, out eval))
            {
                eval = L2Ue2MaterialChain.Evaluate(propsPackage, name, chainProps);
                _evalByName[evalKey] = eval;
            }
            // TwoSided runs after L2Ue2MaterialApply retargets SpeedTree/URP imports to L2 world shaders
            // (committed mats may still carry SpeedTree8, which has no _Cull until role apply).
            // Ordinary imported URP foliage is a UE2 Shader chain too: its
            // AlphaTest/AlphaRef must reach the material even when no UV or
            // combiner operation needs the chain shader. Otherwise leaves
            // stay opaque and lose their back faces on the login vista.
            if (!L2Ue2MaterialChain.NeedsChainShader(eval))
            {
                // Alpha-blended Opacity without AlphaTest (ZWrite=false ferns) is the same
                // case: the blend factors and ZWrite must reach the imported URP material.
                if (eval.AlphaTest || L2Ue2MaterialApply.IsBlended(eval))
                {
                    TryUpgradeEvalOnSlot(
                        source, current, name, propsPackage, eval, mats, m,
                        driven, seen, appliedThisPass, ref dirty);
                }
                else if (ShouldApplyOpaqueWorldState(shaderName, eval))
                {
                    // Baked map StaticMeshes still reference FBX URP Lit forks (#2842). Simple
                    // opaque UTexture / Modulate2X-only Shader rows must still reach StaticMeshModulate2X.
                    TryUpgradeEvalOnSlot(
                        source, current, name, propsPackage, eval, mats, m,
                        driven, seen, appliedThisPass, ref dirty);
                }
                continue;
            }
            if (!L2Ue2MaterialApply.TexturePackageAgrees(
                    CurrentTextureName(source),
                    eval.DiffuseTexture,
                    _names,
                    _packages,
                    out string packageDetail))
            {
                if (_logged.Add(name))
                    Debug.LogError("[Ue2Material] material " + name + " " + packageDetail);
                continue;
            }
            TryUpgradeEvalOnSlot(
                source, current, name, propsPackage, eval, mats, m,
                driven, seen, appliedThisPass, ref dirty);
        }
        if (dirty)
            renderer.sharedMaterials = mats;
    }

    static bool ShouldApplyOpaqueWorldState(string shaderName, L2Ue2MaterialChain.Eval eval)
    {
        if (eval == null || eval.AlphaTest || L2Ue2MaterialApply.IsBlended(eval))
            return false;
        if (eval.Errors != null && eval.Errors.Count > 0 && !eval.IsBareTexture)
            return false;
        return string.Equals(shaderName, "Universal Render Pipeline/Lit", StringComparison.Ordinal);
    }

    bool TryResolveBareWorldEval(
        string materialName,
        string meshTexturePackageHint,
        out string propsPackage,
        out L2Ue2MaterialChain.Eval eval)
    {
        propsPackage = null;
        eval = null;
        if (string.IsNullOrEmpty(materialName))
            return false;
        if (L2TwoSidedMaterials.TryGetPropsIndexPackage(null, materialName, out propsPackage))
            return false;
        if (!L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage(materialName, meshTexturePackageHint, out propsPackage)
            && !TryGetUniqueIndexPackage(materialName, out propsPackage))
        {
            L2StaticMeshCommittedMatBinding.LogAmbiguousWorldTexturePackageIfUnresolved(
                materialName, meshTexturePackageHint);
            return false;
        }
        if (!L2StaticMeshMaterialRole.TryGetRole(propsPackage, materialName, out string role)
            || role == L2StaticMeshMaterialRole.RoleActor)
            return false;
        if (!HasTextureIndexRow(materialName, propsPackage))
            return false;
        eval = L2Ue2MaterialChain.BareCommittedWorldTexture(propsPackage, materialName);
        return true;
    }

    bool TryGetUniqueIndexPackage(string shortName, out string package)
    {
        package = null;
        string found = null;
        for (int i = 0; i < _names.Count; i++)
        {
            if (!string.Equals(_names[i], shortName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (found == null)
                found = _packages[i];
            else if (!string.Equals(found, _packages[i], StringComparison.OrdinalIgnoreCase))
                return false;
        }
        package = found;
        return !string.IsNullOrEmpty(package);
    }

    bool HasTextureIndexRow(string shortName, string package)
    {
        if (string.IsNullOrEmpty(shortName) || string.IsNullOrEmpty(package))
            return false;
        for (int i = 0; i < _names.Count; i++)
        {
            if (string.Equals(_names[i], shortName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(_packages[i], package, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    bool TryUpgradeEvalOnSlot(
        Material source,
        Material current,
        string name,
        string propsPackage,
        L2Ue2MaterialChain.Eval eval,
        Material[] mats,
        int slot,
        List<Driven> driven,
        HashSet<int> seen,
        HashSet<int> appliedThisPass,
        ref bool dirty)
    {
        if ((L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(source)
                || L2StaticMeshCommittedMatBinding.ShouldBindCommittedWorldMaterial(source, propsPackage, name))
            && L2StaticMeshCommittedMatBinding.TryLoadCommittedWorldMaterial(propsPackage, name, out Material committed))
            source = committed;
        int sourceId = source.GetInstanceID();
        Material inst = Instance(source);
        if (appliedThisPass.Add(sourceId))
        {
            _resolvingMaterial = name;
            L2Ue2MaterialApply.Apply(inst, eval, Time.time, ResolveTexture, propsPackage);
            L2TwoSidedMaterials.Apply(inst, eval.TwoSided, name);
        }
        if (!ReferenceEquals(inst, current))
        {
            mats[slot] = inst;
            dirty = true;
        }
        if (L2Ue2MaterialChain.NeedsChainShader(eval) && seen.Add(inst.GetInstanceID()))
            driven.Add(new Driven { Material = inst, Eval = eval });
        return true;
    }

    static string EvalCacheKey(string propsPackage, string materialName) =>
        propsPackage + "\0" + materialName;

    static string ChainMissKey(string propsPackage, string materialName) =>
        propsPackage + ":" + materialName;

    bool TryGetPackageChain(
        Material source,
        string materialName,
        string meshTexturePackageHint,
        out string propsPackage,
        out IReadOnlyDictionary<string, string> chainProps)
    {
        propsPackage = null;
        chainProps = null;
        if (source == null || string.IsNullOrEmpty(materialName))
            return false;
        if (!L2TwoSidedMaterials.TryGetPropsIndexPackage(source, materialName, out propsPackage))
        {
            if (L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage(materialName, meshTexturePackageHint, out propsPackage))
            {
                if (L2TwoSidedMaterials.TryGetPackageChainProps(propsPackage, materialName, out chainProps))
                    return true;
            }
            return false;
        }
        string missKey = ChainMissKey(propsPackage, materialName);
        if (_chainMiss.Contains(missKey))
            return false;
        if (L2TwoSidedMaterials.TryGetPackageChainProps(propsPackage, materialName, out chainProps))
            return true;
        _chainMiss.Add(missKey);
        return false;
    }

    void EnsureIndex()
    {
        if (_names.Count > 0)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, IndexRelative);
        L2Ue2MaterialApply.LoadIndex(path, _names, _packages, _paths);
    }

    Texture ResolveTexture(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        if (_loaded.TryGetValue(reference, out Texture cached))
            return cached;
        if (!_missing.Add(reference))
            return null;
        var errors = new List<string>();
        string resourcePath = L2Ue2MaterialApply.PickTexturePath(
            _names, _packages, _paths, reference, errors, _resolvingMaterial);
        if (resourcePath == null)
        {
            if (errors.Count == 0)
                Debug.LogError("[Ue2Material] material " + _resolvingMaterial + " texture " + reference + " missing");
            for (int i = 0; i < errors.Count; i++)
                Debug.LogError(errors[i]);
            return null;
        }
        Texture tex = Resources.Load<Texture>(resourcePath);
        if (tex == null)
        {
            Debug.LogError("[Ue2Material] material " + _resolvingMaterial + " texture " + reference + " missing");
            return null;
        }
        _missing.Remove(reference);
        _loaded[reference] = tex;
        return tex;
    }

    Material Instance(Material source)
    {
        int id = source.GetInstanceID();
        if (s_instances.TryGetValue(id, out Material existing) && existing != null)
            return existing;
        var inst = new Material(source) { name = BaseName(source.name) };
        s_instances[id] = inst;
        s_sourceByOwned[inst.GetInstanceID()] = source;
        return inst;
    }

    static string CurrentTextureName(Material source)
    {
        if (source == null)
            return null;
        Texture tex = source.mainTexture;
        if (tex == null && source.HasProperty("_MainTex"))
            tex = source.GetTexture("_MainTex");
        if (tex == null && source.HasProperty("_BaseMap"))
            tex = source.GetTexture("_BaseMap");
        return tex != null ? tex.name : null;
    }

    static string BaseName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;
        const string suffix = " (Instance)";
        if (name.EndsWith(suffix, StringComparison.Ordinal))
            return name.Substring(0, name.Length - suffix.Length);
        return name;
    }
}