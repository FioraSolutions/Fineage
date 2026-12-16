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
    public const string CommittedMatIndexRelative = "Data/Meta/Materials/staticmesh-material-committed-mat.tsv";

    public const string RoleStaticMesh = "static_mesh";
    public const string RoleTreeLeaf = "tree_leaf";
    public const string RoleDecoGrass = "deco_grass";
    public const string RoleActor = "actor";

    public const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";

    static Dictionary<string, string> _byKey;
    static Dictionary<string, string> _committedMatByRoleKey;
    static Dictionary<string, (string Package, string ShaderName)> _committedMatByAssetPath;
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
        _committedMatByRoleKey = new Dictionary<string, string>(StringComparer.Ordinal);
        _committedMatByAssetPath = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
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

        string committedPath = Path.Combine(Application.streamingAssetsPath, CommittedMatIndexRelative);
        if (!File.Exists(committedPath))
        {
            Debug.LogError("[StaticMeshMaterialRole] committed mat index missing at " + committedPath);
            return;
        }
        string[] committedLines = File.ReadAllLines(committedPath);
        for (int i = 0; i < committedLines.Length; i++)
        {
            string line = committedLines[i];
            if (string.IsNullOrEmpty(line) || (i == 0 && line.StartsWith("package\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 3 || cells[0].Length == 0 || cells[1].Length == 0 || cells[2].Length == 0)
            {
                Debug.LogError("[StaticMeshMaterialRole] " + committedPath + ":" + (i + 1) + " unparseable");
                continue;
            }
            string matPath = cells[2].Replace('\\', '/');
            _committedMatByRoleKey[Key(cells[0], cells[1])] = matPath;
            if (!_committedMatByAssetPath.ContainsKey(matPath))
                _committedMatByAssetPath.Add(matPath, (cells[0], cells[1]));
        }
    }

    /// <summary>
    /// Texture package for Apply from committed-mat or ue2-props-index only (no chain fallback, no id parse).
    /// </summary>
    public static string RequirePropsPackage(UnityEngine.Material material, string shaderMaterialName)
    {
        if (material == null)
        {
            throw new InvalidDataException("[StaticMeshMaterialRole] material "
                + (shaderMaterialName ?? "<null>")
                + " RequirePropsPackage needs Material asset; no row without asset path");
        }

        EnsureLoaded();
        string id = shaderMaterialName ?? material.name ?? "<null>";
#if UNITY_EDITOR
        string matPath = UnityEditor.AssetDatabase.GetAssetPath(material);
        if (!string.IsNullOrEmpty(matPath)
            && _committedMatByAssetPath.TryGetValue(matPath.Replace('\\', '/'), out var row))
        {
            if (!string.Equals(row.ShaderName, shaderMaterialName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] material " + id
                    + " committed row " + row.Package + "." + row.ShaderName + " at " + matPath
                    + " disagrees with shader name " + shaderMaterialName
                    + " (" + CommittedMatIndexRelative + ")");
            }
            return row.Package;
        }
#endif
        if (!L2TwoSidedMaterials.TryGetPropsIndexPackage(material, shaderMaterialName, out string package))
        {
            throw new InvalidDataException("[StaticMeshMaterialRole] material " + id
                + " has no props package in " + CommittedMatIndexRelative
                + " or " + L2TwoSidedMaterials.PropsIndexRelative);
        }
        return package;
    }

    /// <summary>Assets/Resources/.../*.mat path for a shader-role row (exact mapping from extraction index).</summary>
    public static string RequireCommittedMatAssetPath(string package, string shaderMaterialName)
    {
        EnsureLoaded();
        string id = package + "." + shaderMaterialName;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(shaderMaterialName))
            throw new InvalidDataException("[StaticMeshMaterialRole] " + id + ": empty package or shader material name");
        if (!_committedMatByRoleKey.TryGetValue(Key(package, shaderMaterialName), out string matPath))
        {
            throw new InvalidDataException("[StaticMeshMaterialRole] " + id
                + ": no committed .mat in " + CommittedMatIndexRelative
                + "; re-run tools/interlude-extract/build_staticmesh_material_shader_roles.py");
        }
        if (!File.Exists(matPath))
        {
            throw new InvalidDataException("[StaticMeshMaterialRole] " + id + ": committed mat missing at " + matPath
                + " (row in " + CommittedMatIndexRelative + ")");
        }
        return matPath;
    }

    /// <summary>Test-only: reload after replacing StreamingAssets index.</summary>
    public static void ReloadForEditor()
    {
        _loaded = false;
        _byKey = null;
        _committedMatByRoleKey = null;
        _committedMatByAssetPath = null;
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