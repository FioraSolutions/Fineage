#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Resolves UE2 chain texture references to project <see cref="Texture"/> assets using the
/// same <see cref="L2Ue2MaterialApply.PickTexturePath"/> index as
/// <see cref="L2InterludeMaterialBinder"/> and <see cref="L2Ue2MaterialRuntime"/>.
/// </summary>
public static class L2Ue2ChainTextureResolve
{
    const string TextureScanRoot = "Assets/Resources/Data/Textures";

    static readonly Dictionary<string, string> ChainAssets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly List<string> ChainNames = new List<string>();
    static readonly List<string> ChainPackages = new List<string>();
    static readonly List<string> ChainResources = new List<string>();

    public static void ResetIndex()
    {
        ChainAssets.Clear();
        ChainNames.Clear();
        ChainPackages.Clear();
        ChainResources.Clear();
    }

    public static void BuildIndex(IReadOnlyDictionary<string, List<string>> texByShortName)
    {
        ResetIndex();
        if (texByShortName == null)
            return;
        foreach (KeyValuePair<string, List<string>> kv in texByShortName)
        {
            for (int i = 0; i < kv.Value.Count; i++)
                AddTexturePath(kv.Key, kv.Value[i]);
        }
    }

    public static Texture Load(string reference, string materialName)
    {
        if (ChainNames.Count == 0)
            BuildIndex(TextureIndexUnder(TextureScanRoot));
        var errors = new List<string>();
        string resource = L2Ue2MaterialApply.PickTexturePath(
            ChainNames, ChainPackages, ChainResources, reference, errors, materialName);
        for (int i = 0; i < errors.Count; i++)
            Debug.LogError(errors[i]);
        if (resource == null)
            return null;
        if (!ChainAssets.TryGetValue(resource, out string assetPath))
        {
            Debug.LogError("[Ue2Material] material " + materialName + " texture " + reference + " missing");
            return null;
        }
        return AssetDatabase.LoadAssetAtPath<Texture>(assetPath);
    }

    static Dictionary<string, List<string>> TextureIndexUnder(string root)
    {
        var tex = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string n = Path.GetFileNameWithoutExtension(p);
            if (!tex.TryGetValue(n, out List<string> list))
                tex[n] = list = new List<string>();
            list.Add(p);
        }
        return tex;
    }

    static void AddTexturePath(string shortName, string assetPath)
    {
        assetPath = assetPath.Replace('\\', '/');
        const string marker = "/Textures/";
        int at = assetPath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
            return;
        string rel = assetPath.Substring(at + marker.Length);
        int slash = rel.IndexOf('/');
        string package = slash > 0 ? rel.Substring(0, slash) : "";
        string noExt = Path.ChangeExtension(rel, null).Replace('\\', '/');
        string resource = "Data/Textures/" + noExt;
        ChainNames.Add(shortName);
        ChainPackages.Add(package);
        ChainResources.Add(resource);
        if (!ChainAssets.ContainsKey(resource))
            ChainAssets.Add(resource, assetPath);
    }
}
#endif