using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Committed material binding for map static meshes: actor <c>Skins[]</c> overrides first,
/// then canonical rows from <see cref="L2StaticMeshMaterialRole.CommittedMatIndexRelative"/>.
/// FBX import placeholders under <c>StaticMeshes/*/Materials/</c> (URP Lit) are not final slots.
/// </summary>
public static class L2StaticMeshCommittedMatBinding
{
    const string UrpLitShaderName = "Universal Render Pipeline/Lit";

    static readonly HashSet<string> LoggedAmbiguousWorldTexturePackages =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetAmbiguousWorldTexturePackageLog()
    {
        LoggedAmbiguousWorldTexturePackages.Clear();
    }

    /// <summary>
    /// FBX importer forks under <c>Assets/Resources/Data/StaticMeshes/*/Materials/</c> using stock URP Lit.
    /// </summary>
    public static bool IsStaticMeshesPackageUrpLitFork(Material mat)
    {
        if (mat == null || mat.shader == null)
            return false;
        if (!string.Equals(mat.shader.name, UrpLitShaderName, StringComparison.Ordinal))
            return false;
        return IsUrpLitImporterPlaceholderAtPath(GetMaterialAssetPathOrEmpty(mat), mat, onlyStaticMeshesFork: true);
    }

    static string GetMaterialAssetPathOrEmpty(Material mat)
    {
#if UNITY_EDITOR
        return mat == null ? string.Empty : AssetDatabase.GetAssetPath(mat) ?? string.Empty;
#else
        return string.Empty;
#endif
    }

    public static bool ShouldReplaceSlotMaterial(Material mat) =>
        mat == null || IsUrpLitImporterPlaceholder(mat);

    /// <summary>
    /// Retail UE2 <c>Material=None</c> sections still have render triangles; umodel/Blender export names
    /// those PSK slots <c>material_{slotIndex}</c> and Unity keeps a URP Lit fork under StaticMeshes.
    /// </summary>
    public static bool IsUe2NoneMaterialSlotImporterFork(Material mat, int ue2SlotIndex)
    {
        if (mat == null || ue2SlotIndex < 0)
            return false;
        if (!IsStaticMeshesPackageUrpLitFork(mat))
            return false;
        string stem = L2TwoSidedMaterials.BaseName(mat.name);
        if (string.IsNullOrEmpty(stem))
            return false;
        return string.Equals(stem, "material_" + ue2SlotIndex, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// <c>Assets/Resources/...</c> committed mat path from
    /// <see cref="L2StaticMeshMaterialRole.CommittedMatIndexRelative"/> to a
    /// <see cref="Resources.Load{T}"/> path (no extension).
    /// </summary>
    public static string CommittedMatPathToResourcesRelative(string assetsResourcesMatPath)
    {
        if (string.IsNullOrEmpty(assetsResourcesMatPath))
            return null;
        string path = assetsResourcesMatPath.Replace('\\', '/');
        const string prefix = "Assets/Resources/";
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;
        path = path.Substring(prefix.Length);
        if (path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            path = path.Substring(0, path.Length - 4);
        return path;
    }

    /// <summary>
    /// Canonical world material from the committed-mat index (player + editor).
    /// FBX <c>StaticMeshes/*/Materials</c> URP Lit forks are not upgraded from their own serialized state.
    /// </summary>
    public static bool TryLoadCommittedWorldMaterial(string package, string shaderMaterialName, out Material material)
    {
        material = null;
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(shaderMaterialName))
            return false;
        if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, shaderMaterialName, out string matPath))
            return false;
        string resourcePath = CommittedMatPathToResourcesRelative(matPath);
        if (string.IsNullOrEmpty(resourcePath))
        {
            Debug.LogError("[StaticMesh] committed mat path is not under Assets/Resources/: " + matPath);
            return false;
        }
        material = Resources.Load<Material>(resourcePath);
        if (material == null)
            Debug.LogError("[StaticMesh] committed mat missing at Resources/" + resourcePath
                + " (index " + matPath + ")");
        return material != null;
    }

    /// <summary>
    /// FBX / texture import often leaves <c>m_Name</c> as the stock URP Lit label while the asset file
    /// stem is the UE2 shader or texture name. Bind paths must use the stem, not <see cref="Material.name"/>.
    /// </summary>
    public static bool IsUrpLitImporterPlaceholder(Material mat)
    {
        if (mat == null || mat.shader == null)
            return false;
        if (!string.Equals(mat.shader.name, UrpLitShaderName, StringComparison.Ordinal))
            return false;
        return IsUrpLitImporterPlaceholderAtPath(GetMaterialAssetPathOrEmpty(mat), mat, onlyStaticMeshesFork: false);
    }

    /// <summary>
    /// Shared path rule for FBX URP Lit forks under <c>StaticMeshes/*/Materials</c> and uncommitted
    /// texture-package imports that still carry Unity's default <see cref="UrpLitShaderName"/> object name.
    /// </summary>
    static bool IsUrpLitImporterPlaceholderAtPath(string path, Material mat, bool onlyStaticMeshesFork)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        path = path.Replace('\\', '/');
        bool staticMeshFork = path.IndexOf("/Data/StaticMeshes/", StringComparison.Ordinal) >= 0
            && path.IndexOf("/Materials/", StringComparison.Ordinal) >= 0;
        if (onlyStaticMeshesFork)
            return staticMeshFork;
        if (staticMeshFork)
            return true;
        return path.IndexOf("/Data/Textures/", StringComparison.Ordinal) >= 0
            && path.IndexOf("/Materials/", StringComparison.Ordinal) >= 0
            && mat != null
            && string.Equals(mat.name, UrpLitShaderName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolves the UE2 texture package for a bare world material, preferring the mesh actor's package when the
    /// short name is ambiguous across packages (e.g. <c>di_wood</c> in both <c>dion_northvillage_t</c> and <c>dion_v_tx</c>).
    /// </summary>
    public static bool TryResolveWorldTexturePackage(string materialName, string meshTexturePackageHint, out string propsPackage)
    {
        propsPackage = null;
        if (string.IsNullOrEmpty(materialName))
            return false;
        if (!string.IsNullOrEmpty(meshTexturePackageHint)
            && L2StaticMeshMaterialRole.TryGetRole(meshTexturePackageHint, materialName, out _))
        {
            propsPackage = meshTexturePackageHint;
            return true;
        }
        if (L2StaticMeshMaterialRole.TryGetUniquePackage(materialName, out propsPackage))
            return true;
        return false;
    }

    /// <summary>
    /// After <see cref="TryResolveWorldTexturePackage"/> and any texture-index fallback both fail,
    /// logs at most once per ambiguous short name (e.g. <c>di_wood</c>).
    /// </summary>
    public static void LogAmbiguousWorldTexturePackageIfUnresolved(
        string materialName,
        string meshTexturePackageHint)
    {
        if (string.IsNullOrEmpty(materialName))
            return;
        if (!L2StaticMeshMaterialRole.IsAmbiguousPackageShortName(materialName))
            return;
        if (!LoggedAmbiguousWorldTexturePackages.Add(materialName))
            return;
        Debug.LogError(
            "[StaticMesh] ambiguous world material " + materialName
            + ": short name exists in multiple texture packages"
            + (string.IsNullOrEmpty(meshTexturePackageHint)
                ? "; pass meshRef texture package hint (e.g. Dion_NorthVillage_S → dion_northvillage_t)."
                : "; mesh package hint " + meshTexturePackageHint + " has no role row for this material."));
    }

    /// <summary>
    /// Player builds: swap stock URP Lit for committed world materials when package + stem resolved.
    /// </summary>
    public static bool ShouldBindCommittedWorldMaterial(
        Material source,
        string propsPackage,
        string shaderMaterialName)
    {
        if (source == null || source.shader == null || string.IsNullOrEmpty(shaderMaterialName))
            return false;
        if (!string.Equals(source.shader.name, UrpLitShaderName, StringComparison.Ordinal))
            return false;
        return L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(propsPackage, shaderMaterialName, out _);
    }

    /// <summary>UE2 shader/texture basename for props lookup and chain evaluation.</summary>
    public static bool TryGetShaderMaterialName(Material material, string assetPath, out string shaderMaterialName)
    {
        shaderMaterialName = null;
        if (material == null)
            return false;
#if UNITY_EDITOR
        if (string.IsNullOrEmpty(assetPath))
            assetPath = AssetDatabase.GetAssetPath(material);
#endif
        string stem = string.IsNullOrEmpty(assetPath)
            ? null
            : Path.GetFileNameWithoutExtension(assetPath.Replace('\\', '/'));
        if (IsUrpLitImporterPlaceholder(material) && !string.IsNullOrEmpty(stem))
        {
            shaderMaterialName = stem;
            return true;
        }
        if (!string.IsNullOrEmpty(material.name) && !string.Equals(material.name, UrpLitShaderName, StringComparison.Ordinal))
        {
            shaderMaterialName = L2TwoSidedMaterials.BaseName(material.name);
            return !string.IsNullOrEmpty(shaderMaterialName);
        }
        if (!string.IsNullOrEmpty(stem))
        {
            shaderMaterialName = stem;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Committed world mesh slot that uses a plain UTexture (texture-index row, no Shader props).
    /// </summary>
    public static bool IsBareCommittedWorldTextureSlot(string shaderMaterialName)
    {
        if (string.IsNullOrEmpty(shaderMaterialName))
            return false;
        if (!L2StaticMeshMaterialRole.TryGetUniquePackage(shaderMaterialName, out string package))
            return false;
        if (L2TwoSidedMaterials.TryGetPackageProps(package, shaderMaterialName, out _))
            return false;
        if (!L2StaticMeshMaterialRole.TryGetRole(package, shaderMaterialName, out string role))
            return false;
        return role == L2StaticMeshMaterialRole.RoleStaticMesh;
    }

    /// <summary>
    /// FBX importer placeholders under <c>StaticMeshes/*/Materials/</c> (e.g. <c>material_4</c>) are
    /// replaced during <see cref="L2StaticMeshActorMaterialSlots.AssignMissingSlots"/>; MatBinder must
    /// not treat them as missing UE2 shader props.
    /// </summary>
    public static bool ShouldSkipMatBinderUntexturedUrpFork(
        Material mat,
        string shaderMaterialName,
        System.Collections.Generic.IReadOnlyDictionary<string, string> propsByShaderName)
    {
        if (mat == null || string.IsNullOrEmpty(shaderMaterialName))
            return false;
        if (!IsStaticMeshesPackageUrpLitFork(mat))
            return false;
        if (IsBareCommittedWorldTextureSlot(shaderMaterialName))
            return false;
        if (propsByShaderName != null && propsByShaderName.ContainsKey(shaderMaterialName))
            return false;
        if (L2StaticMeshMaterialRole.TryGetUniquePackage(shaderMaterialName, out string package)
            && L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, shaderMaterialName, out _))
            return false;
        return true;
    }

#if UNITY_EDITOR
    public static Material LoadCommittedMaterial(string ueMaterialRef, string meshPackageFolder = null)
    {
        if (string.IsNullOrEmpty(ueMaterialRef))
            return null;
        string explicitPackage = L2Ue2MaterialChain.PackageName(ueMaterialRef);
        string shortName = L2Ue2MaterialChain.ShortName(ueMaterialRef);
        if (string.IsNullOrEmpty(shortName))
            return null;
        bool hasExplicitPackage = !string.IsNullOrEmpty(explicitPackage);
        // Retail StaticMesh props use Texture'Skins.<name>'; Skins is not a texture package index key.
        bool skinsMaterialAlias = hasExplicitPackage
            && explicitPackage.Equals("Skins", StringComparison.OrdinalIgnoreCase);
        if (skinsMaterialAlias
            && L2StaticMeshMaterialRole.TryGetCommittedMatAssetPathForSkinsShortName(
                shortName, meshPackageFolder, out string skinsMatPath))
        {
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(skinsMatPath);
        }

        string package = skinsMaterialAlias ? null : explicitPackage;
        if (string.IsNullOrEmpty(package) && !string.IsNullOrEmpty(meshPackageFolder))
            package = L2StaticMeshMaterialRole.TexturePackageForMeshPackage(meshPackageFolder);
        if (string.IsNullOrEmpty(package)
            && !L2StaticMeshMaterialRole.TryGetUniquePackage(shortName, out package))
            return null;
        if (string.IsNullOrEmpty(package))
            return null;
        if (skinsMaterialAlias
            && L2StaticMeshMaterialRole.TryGetCommittedMatAssetPathForSkinsShortName(
                shortName, meshPackageFolder, out string skinsMatPath))
        {
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(skinsMatPath);
        }

        if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, shortName, out string matPath))
        {
            if (hasExplicitPackage && !skinsMaterialAlias)
            {
                Debug.LogError(
                    "[StaticMesh] committed material '" + shortName + "' in explicit UE package '" + explicitPackage
                    + "' has no row in staticmesh-material-committed-mat.tsv"
                    + (string.IsNullOrEmpty(meshPackageFolder) ? "" : " (meshPkg=" + meshPackageFolder + ")"));
                return null;
            }

            string meshTexPkg = string.IsNullOrEmpty(meshPackageFolder)
                ? null
                : L2StaticMeshMaterialRole.TexturePackageForMeshPackage(meshPackageFolder);
            if (!string.IsNullOrEmpty(meshTexPkg)
                && L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(meshTexPkg, shortName, out matPath))
            {
                // Bare short name: mesh texture-package hint only (no cross-package guess when ref names a package).
            }
            else
            {
                string texPkgHint = meshTexPkg;
                string resolvedPkg = null;
                if (!TryResolveWorldTexturePackage(shortName, texPkgHint, out resolvedPkg)
                    && !L2StaticMeshMaterialRole.TryGetUniquePackage(shortName, out resolvedPkg))
                {
                    Debug.LogError(
                        "[StaticMesh] committed material '" + shortName
                        + "' did not resolve (meshPkg=" + (meshPackageFolder ?? "") + ")");
                    return null;
                }

                if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(resolvedPkg, shortName, out matPath))
                {
                    Debug.LogError(
                        "[StaticMesh] committed material missing for " + resolvedPkg + "." + shortName);
                    return null;
                }
            }
        }

        return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(matPath);
    }

    public static void RequireTreeLeafShader(Material mat, string meshRef, int slot, string ueMaterialRef)
    {
        if (mat == null || mat.shader == null || string.IsNullOrEmpty(ueMaterialRef))
            return;
        string package = L2Ue2MaterialChain.PackageName(ueMaterialRef);
        string shortName = L2Ue2MaterialChain.ShortName(ueMaterialRef);
        if (!L2StaticMeshMaterialRole.TryGetRole(package, shortName, out string role)
            || role != L2StaticMeshMaterialRole.RoleTreeLeaf)
            return;
        if (!string.Equals(mat.shader.name, L2Ue2MaterialApply.TreeLeafShaderName, StringComparison.Ordinal))
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + slot + " material "
                + package + "." + shortName + " (tree_leaf) bound to " + mat.shader.name
                + " at " + UnityEditor.AssetDatabase.GetAssetPath(mat)
                + "; expected " + L2Ue2MaterialApply.TreeLeafShaderName);
        }
    }
#endif
}