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
    public const string MeshTexturePackageIndexRelative = "Data/Meta/Materials/staticmesh-mesh-texture-package.tsv";

    public const string RoleStaticMesh = "static_mesh";
    public const string RoleTreeLeaf = "tree_leaf";
    public const string RoleDecoGrass = "deco_grass";
    public const string RoleActor = "actor";
    /// <summary>Flameset brazier cards (<c>OB_Brighten</c>, <c>de_fire_*</c> frames) use <see cref="FlameAddShaderName"/>.</summary>
    public const string RoleFlameAdd = "flame_add";
    /// <summary>Flameset additive glow (<c>de_fire_glow_shader</c> combiner) — Ue2Chain render, no pawn-blocking shell.</summary>
    public const string RoleFlameGlow = "flame_glow";

    public const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";
    public const string FlameAddShaderName = "L2/World/FlameAdd";

    static Dictionary<string, string> _byKey;
    static Dictionary<string, string> _uniqueRoleByName;
    static Dictionary<string, string> _uniquePackageByName;
    static Dictionary<string, string> _committedMatByRoleKey;
    static Dictionary<string, string> _meshToTexturePackage;
    static bool _loaded;

    public static bool TryGetRole(string package, string materialName, out string role)
    {
        role = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
            return false;
        return _byKey.TryGetValue(Key(package, materialName), out role);
    }

    /// <summary>
    /// Returns the role for <paramref name="materialName"/> when every row with that short name
    /// in <see cref="IndexRelative"/> agrees on the same role (empty/ambiguous returns false).
    /// </summary>
    public static bool TryGetUniqueRole(string materialName, out string role)
    {
        role = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(materialName))
            return false;
        string nameKey = materialName.ToLowerInvariant();
        if (!_uniqueRoleByName.TryGetValue(nameKey, out string found) || found == null)
            return false;
        role = found;
        return true;
    }

    /// <summary>
    /// Texture package for a material short name when every role row with that name shares one package
    /// (bare UTexture slots mirrored under StaticMeshes package Materials folders).
    /// </summary>
    public static bool TryGetUniquePackage(string materialName, out string package)
    {
        package = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(materialName))
            return false;
        string nameKey = materialName.ToLowerInvariant();
        if (!_uniquePackageByName.TryGetValue(nameKey, out string found) || found == null)
            return false;
        package = found;
        return true;
    }

    /// <summary>
    /// <paramref name="materialName"/> appears under more than one texture package in
    /// <see cref="IndexRelative"/> (e.g. <c>di_wood</c> in <c>dion_northvillage_t</c> and <c>dion_v_tx</c>).
    /// </summary>
    public static bool IsAmbiguousPackageShortName(string materialName)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(materialName))
            return false;
        string nameKey = materialName.ToLowerInvariant();
        return _uniquePackageByName.TryGetValue(nameKey, out string found) && found == null;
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

    /// <summary>
    /// Texture package for a placed static mesh actor (e.g. <c>Dion_NorthVillage_S.Dion_NV_H02</c> → <c>dion_northvillage_t</c>).
    /// Uses <see cref="TexturePackageForMeshPackage"/> against the mesh ref's package folder.
    /// </summary>
    public static bool TryGetTexturePackageForMeshRef(string meshRef, out string texturePackage)
    {
        texturePackage = null;
        if (string.IsNullOrEmpty(meshRef))
            return false;
        string meshPkg = L2Ue2MaterialChain.PackageName(meshRef);
        if (string.IsNullOrEmpty(meshPkg))
            return false;
        texturePackage = TexturePackageForMeshPackage(meshPkg);
        return !string.IsNullOrEmpty(texturePackage);
    }

    /// <summary>
    /// Maps a static mesh package folder (e.g. <c>Dion_SV_S</c>) to its texture package
    /// (<c>dion_sv_t</c>) using committed <c>Resources/Data/Textures/</c> folder names.
    /// </summary>
    public static string TexturePackageForMeshPackage(string meshPkgFolder)
    {
        if (string.IsNullOrEmpty(meshPkgFolder))
            return meshPkgFolder;
        EnsureLoaded();
        if (_meshToTexturePackage != null
            && _meshToTexturePackage.TryGetValue(meshPkgFolder.ToLowerInvariant(), out string mapped))
            return mapped;
        string derived;
        if (meshPkgFolder.EndsWith("_S", StringComparison.OrdinalIgnoreCase))
            derived = meshPkgFolder.Substring(0, meshPkgFolder.Length - 2) + "_t";
        else if (meshPkgFolder.EndsWith("_US", StringComparison.OrdinalIgnoreCase))
            derived = meshPkgFolder.Substring(0, meshPkgFolder.Length - 3) + "_tx";
        else
            derived = meshPkgFolder;
#if UNITY_EDITOR
        string root = Path.Combine(Application.dataPath, "Resources", "Data", "Textures");
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir);
                if (string.Equals(name, derived, StringComparison.OrdinalIgnoreCase))
                    return name;
            }
        }
#endif
        return derived;
    }

    static string Key(string package, string materialName) =>
        package.ToLowerInvariant() + "\t" + materialName.ToLowerInvariant();

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _byKey = new Dictionary<string, string>(StringComparer.Ordinal);
        _uniqueRoleByName = new Dictionary<string, string>(StringComparer.Ordinal);
        _uniquePackageByName = new Dictionary<string, string>(StringComparer.Ordinal);
        _committedMatByRoleKey = new Dictionary<string, string>(StringComparer.Ordinal);
        _meshToTexturePackage = new Dictionary<string, string>(StringComparer.Ordinal);
        string path = Path.Combine(Application.streamingAssetsPath, IndexRelative);
        if (!File.Exists(path))
            throw new FileNotFoundException("[StaticMeshMaterialRole] index missing", path);

        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line) || (i == 0 && line.StartsWith("package\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 3 || cells[0].Length == 0 || cells[1].Length == 0)
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] " + path + ":" + (i + 1) + " unparseable");
            }
            string rowKey = Key(cells[0], cells[1]);
            if (_byKey.ContainsKey(rowKey))
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] duplicate role row " + cells[0] + "\t" + cells[1]
                    + " in " + IndexRelative + " at " + path + ":" + (i + 1));
            }
            _byKey.Add(rowKey, cells[2]);
            string shortKey = cells[1].ToLowerInvariant();
            if (!_uniqueRoleByName.TryGetValue(shortKey, out string existingRole))
                _uniqueRoleByName[shortKey] = cells[2];
            else if (existingRole != null && !string.Equals(existingRole, cells[2], StringComparison.Ordinal))
                _uniqueRoleByName[shortKey] = null;
            if (!_uniquePackageByName.TryGetValue(shortKey, out string existingPkg))
                _uniquePackageByName[shortKey] = cells[0];
            else if (existingPkg != null
                     && !string.Equals(existingPkg, cells[0], StringComparison.OrdinalIgnoreCase))
                _uniquePackageByName[shortKey] = null;
        }

        string committedPath = Path.Combine(Application.streamingAssetsPath, CommittedMatIndexRelative);
        if (!File.Exists(committedPath))
            throw new FileNotFoundException("[StaticMeshMaterialRole] committed mat index missing", committedPath);
        string[] committedLines = File.ReadAllLines(committedPath);
        for (int i = 0; i < committedLines.Length; i++)
        {
            string line = committedLines[i];
            if (string.IsNullOrEmpty(line) || (i == 0 && line.StartsWith("package\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 3 || cells[0].Length == 0 || cells[1].Length == 0 || cells[2].Length == 0)
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] " + committedPath + ":" + (i + 1) + " unparseable");
            }
            string rowKey = Key(cells[0], cells[1]);
            if (_committedMatByRoleKey.ContainsKey(rowKey))
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] duplicate committed-mat row " + cells[0] + "\t" + cells[1]
                    + " in " + CommittedMatIndexRelative + " at " + committedPath + ":" + (i + 1));
            }
            _committedMatByRoleKey.Add(rowKey, cells[2].Replace('\\', '/'));
        }

        string meshTexPath = Path.Combine(Application.streamingAssetsPath, MeshTexturePackageIndexRelative);
        if (!File.Exists(meshTexPath))
            throw new FileNotFoundException("[StaticMeshMaterialRole] mesh texture package index missing", meshTexPath);
        string[] meshTexLines = File.ReadAllLines(meshTexPath);
        for (int i = 0; i < meshTexLines.Length; i++)
        {
            string line = meshTexLines[i];
            if (string.IsNullOrEmpty(line)
                || (i == 0 && line.StartsWith("mesh_package\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 2 || cells[0].Length == 0 || cells[1].Length == 0)
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] " + meshTexPath + ":" + (i + 1)
                    + " unparseable");
            }
            string meshKey = cells[0].ToLowerInvariant();
            if (_meshToTexturePackage.ContainsKey(meshKey))
            {
                throw new InvalidDataException("[StaticMeshMaterialRole] duplicate mesh-texture row " + cells[0]
                    + " in " + MeshTexturePackageIndexRelative);
            }
            _meshToTexturePackage.Add(meshKey, cells[1]);
        }
    }

    public static bool TryGetCommittedMatAssetPath(string package, string shaderMaterialName, out string matPath)
    {
        matPath = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(shaderMaterialName))
            return false;
        return _committedMatByRoleKey.TryGetValue(Key(package, shaderMaterialName), out matPath);
    }

    /// <summary>
    /// Retail StaticMesh props use <c>Texture'Skins.&lt;name&gt;'</c>; resolve committed mats by short name when the
    /// pseudo-package is not indexed, preferring rows under the mesh package's StaticMeshes folder.
    /// </summary>
    public static bool TryGetCommittedMatAssetPathForSkinsShortName(
        string shaderMaterialName,
        string meshPackageFolder,
        out string matPath)
    {
        matPath = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(shaderMaterialName))
            return false;

        string nameKey = shaderMaterialName.ToLowerInvariant();
        string preferStaticPrefix = string.IsNullOrEmpty(meshPackageFolder)
            ? null
            : ("Assets/Resources/Data/StaticMeshes/" + meshPackageFolder + "/").ToLowerInvariant();
        string meshTexPkg = string.IsNullOrEmpty(meshPackageFolder)
            ? null
            : TexturePackageForMeshPackage(meshPackageFolder);
        string fallback = null;

        foreach (KeyValuePair<string, string> row in _committedMatByRoleKey)
        {
            int tab = row.Key.IndexOf('\t');
            if (tab < 0)
                continue;
            string rowName = row.Key.Substring(tab + 1);
            if (!string.Equals(rowName, nameKey, StringComparison.Ordinal))
                continue;

            string path = row.Value;
            if (preferStaticPrefix != null
                && path.Replace('\\', '/').ToLowerInvariant().StartsWith(preferStaticPrefix, StringComparison.Ordinal))
            {
                matPath = path;
                return true;
            }

            if (!string.IsNullOrEmpty(meshTexPkg))
            {
                string rowPkg = row.Key.Substring(0, tab);
                if (string.Equals(rowPkg, meshTexPkg, StringComparison.OrdinalIgnoreCase))
                {
                    matPath = path;
                    return true;
                }
            }

            if (fallback == null)
                fallback = path;
        }

        if (fallback == null)
            return false;
        matPath = fallback;
        return true;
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
        _uniqueRoleByName = null;
        _uniquePackageByName = null;
        _committedMatByRoleKey = null;
        _meshToTexturePackage = null;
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