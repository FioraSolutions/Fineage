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

    readonly List<string> _names = new List<string>();
    readonly List<string> _packages = new List<string>();
    readonly List<string> _paths = new List<string>();
    readonly Dictionary<string, Texture> _loaded = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, Material> _instances = new Dictionary<int, Material>();
    readonly Dictionary<string, L2Ue2MaterialChain.Eval> _evalByName =
        new Dictionary<string, L2Ue2MaterialChain.Eval>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _logged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _chainMiss = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string _resolvingMaterial;
    Driven[] _driven = Array.Empty<Driven>();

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

    public void Rebuild()
    {
        EnsureIndex();
        var driven = new List<Driven>();
        var seen = new HashSet<int>();
        Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] shared = renderers[i].sharedMaterials;
            bool changed = false;
            for (int m = 0; m < shared.Length; m++)
            {
                Material source = shared[m];
                if (source == null)
                    continue;
                string name = BaseName(source.name);
                string shaderName = source.shader != null ? source.shader.name : null;
                if (!L2Ue2MaterialChain.CanUpgradeShader(shaderName))
                    continue;
                if (!TryGetPackageChain(source, name, out string propsPackage,
                        out IReadOnlyDictionary<string, string> chainProps))
                {
                    if (L2TwoSidedMaterials.TryResolve(source, out bool sided))
                        L2TwoSidedMaterials.Apply(source, sided, name);
                    continue;
                }

                string evalKey = EvalCacheKey(propsPackage, name);
                if (!_evalByName.TryGetValue(evalKey, out L2Ue2MaterialChain.Eval eval))
                {
                    eval = L2Ue2MaterialChain.Evaluate(propsPackage, name, chainProps);
                    _evalByName[evalKey] = eval;
                }
                L2TwoSidedMaterials.Apply(source, eval.TwoSided, name);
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
                        Material cutout = Instance(source);
                        // Always re-apply: a prior Rebuild may have instanced
                        // before props/AlphaTest were available, leaving opaque quads.
                        _resolvingMaterial = name;
                        L2Ue2MaterialApply.Apply(cutout, eval, Time.time, ResolveTexture, propsPackage);
                        shared[m] = cutout;
                        changed = true;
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
                int sourceId = source.GetInstanceID();
                bool fresh = !_instances.TryGetValue(sourceId, out Material existing) || existing == null;
                Material inst = Instance(source);
                if (fresh)
                {
                    _resolvingMaterial = name;
                    L2Ue2MaterialApply.Apply(inst, eval, Time.time, ResolveTexture, propsPackage);
                }
                shared[m] = inst;
                changed = true;
                if (seen.Add(inst.GetInstanceID()))
                    driven.Add(new Driven { Material = inst, Eval = eval });
            }
            if (changed)
                renderers[i].sharedMaterials = shared;
        }
        _driven = driven.ToArray();
    }

    static string EvalCacheKey(string propsPackage, string materialName) =>
        propsPackage + "\0" + materialName;

    static string ChainMissKey(string propsPackage, string materialName) =>
        propsPackage + ":" + materialName;

    bool TryGetPackageChain(
        Material source,
        string materialName,
        out string propsPackage,
        out IReadOnlyDictionary<string, string> chainProps)
    {
        propsPackage = null;
        chainProps = null;
        if (source == null || string.IsNullOrEmpty(materialName))
            return false;
        if (!L2TwoSidedMaterials.TryGetPropsIndexPackage(source, materialName, out propsPackage))
            return false;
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
        if (_instances.TryGetValue(id, out Material existing) && existing != null)
            return existing;
        var inst = new Material(source) { name = BaseName(source.name) };
        _instances[id] = inst;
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
