using System;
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

    /// <summary>
    /// FBX importer forks under <c>Assets/Resources/Data/StaticMeshes/*/Materials/</c> using stock URP Lit.
    /// </summary>
    public static bool IsStaticMeshesPackageUrpLitFork(Material mat)
    {
        if (mat == null || mat.shader == null)
            return false;
        if (!string.Equals(mat.shader.name, UrpLitShaderName, StringComparison.Ordinal))
            return false;
#if UNITY_EDITOR
        string path = UnityEditor.AssetDatabase.GetAssetPath(mat);
        if (string.IsNullOrEmpty(path))
            return false;
        path = path.Replace('\\', '/');
        return path.IndexOf("/Data/StaticMeshes/", StringComparison.Ordinal) >= 0
            && path.IndexOf("/Materials/", StringComparison.Ordinal) >= 0;
#else
        return false;
#endif
    }

    public static bool ShouldReplaceSlotMaterial(Material mat) =>
        mat == null || IsUrpLitImporterPlaceholder(mat);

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
#if !UNITY_EDITOR
        // Player: importer forks keep the UE2 stem as material.name on stock URP Lit.
        return !string.Equals(mat.name, UrpLitShaderName, StringComparison.Ordinal);
#else
        string path = AssetDatabase.GetAssetPath(mat);
        if (string.IsNullOrEmpty(path))
            return false;
        path = path.Replace('\\', '/');
        if (path.IndexOf("/Data/StaticMeshes/", StringComparison.Ordinal) >= 0
            && path.IndexOf("/Materials/", StringComparison.Ordinal) >= 0)
            return true;
        if (path.IndexOf("/Data/Textures/", StringComparison.Ordinal) >= 0
            && path.IndexOf("/Materials/", StringComparison.Ordinal) >= 0
            && string.Equals(mat.name, UrpLitShaderName, StringComparison.Ordinal))
            return true;
        return false;
#endif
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
        string package = L2Ue2MaterialChain.PackageName(ueMaterialRef);
        string shortName = L2Ue2MaterialChain.ShortName(ueMaterialRef);
        if (string.IsNullOrEmpty(shortName))
            return null;
        if (string.IsNullOrEmpty(package) && !string.IsNullOrEmpty(meshPackageFolder))
            package = L2StaticMeshMaterialRole.TexturePackageForMeshPackage(meshPackageFolder);
        if (string.IsNullOrEmpty(package)
            && !L2StaticMeshMaterialRole.TryGetUniquePackage(shortName, out package))
            return null;
        if (string.IsNullOrEmpty(package))
            return null;
        if (!L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, shortName, out string matPath))
            return null;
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