using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Shader role for world materials from <c>Data/Meta/Materials/staticmesh-material-shader-role.tsv</c>.
/// <see cref="RoleTreeLeaf"/> follows retail <c>UStaticMesh.bSwayObject</c> (ue2-staticmesh-sway.tsv)
/// and TerrainInfo DecoLayer static meshes — not EnableCollision.
/// </summary>
public static class L2StaticMeshMaterialRole
{
    public const string IndexRelative = "Data/Meta/Materials/staticmesh-material-shader-role.tsv";

    public const string RoleStaticMesh = "static_mesh";
    public const string RoleTreeLeaf = "tree_leaf";
    public const string RoleActor = "actor";

    public const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";

    static Dictionary<string, string> _byKey;
    static bool _loaded;

    public static bool TryGetRole(string package, string materialName, out string role)
    {
        role = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
            return false;
        return _byKey.TryGetValue(Key(package, materialName), out role);
    }

    public static string Require(string package, string materialName, string context)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
        {
            ThrowMissing(package, materialName, context, "empty package or material name");
            return null;
        }

        if (TryGetRole(package, materialName, out string role))
            return role;

        ThrowMissing(package, materialName, context, "no row in " + IndexRelative);
        return null;
    }

    public static bool TryGetFromMaterialPath(string assetPath, string materialName, out string role)
    {
        role = null;
        if (string.IsNullOrEmpty(assetPath))
            return false;
        string package = PackageFromResourcesPath(assetPath);
        if (package == null)
            return false;
        EnsureLoaded();
        return _byKey.TryGetValue(Key(package, materialName), out role);
    }

    public static string PackageFromResourcesPath(string assetPath)
    {
        string[] seg = assetPath.Split('/');
        for (int i = 0; i < seg.Length; i++)
        {
            if (seg[i] == "Data" && i + 2 < seg.Length &&
                (seg[i + 1] == "Textures" || seg[i + 1] == "SysTextures"))
                return seg[i + 2];
        }
        return null;
    }

    static string Key(string package, string materialName) =>
        package.ToLowerInvariant() + "\t" + materialName.ToLowerInvariant();

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _byKey = new Dictionary<string, string>(StringComparer.Ordinal);
        string path = Path.Combine(Application.streamingAssetsPath, IndexRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[StaticMeshMaterialRole] index missing at " + path);
            return;
        }

        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line) || (i == 0 && line.StartsWith("package\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 3 || cells[0].Length == 0 || cells[1].Length == 0)
            {
                Debug.LogError("[StaticMeshMaterialRole] " + path + ":" + (i + 1) + " unparseable");
                continue;
            }
            _byKey[Key(cells[0], cells[1])] = cells[2];
        }
    }

    /// <summary>Test-only: reload after replacing StreamingAssets index.</summary>
    public static void ReloadForEditor()
    {
        _loaded = false;
        _byKey = null;
        EnsureLoaded();
    }

    static void ThrowMissing(string package, string materialName, string context, string detail)
    {
        string id = "material " + materialName + " package " + package;
        if (!string.IsNullOrEmpty(context))
            id += " (" + context + ")";
        Debug.LogError("[StaticMeshMaterialRole] " + id + ": " + detail);
        throw new InvalidDataException("[StaticMeshMaterialRole] " + id + ": " + detail);
    }
}