using System;
using System.IO;
using UnityEngine;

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
        mat == null || IsStaticMeshesPackageUrpLitFork(mat);

#if UNITY_EDITOR
    public static Material LoadCommittedMaterial(string ueMaterialRef)
    {
        if (string.IsNullOrEmpty(ueMaterialRef))
            return null;
        string package = L2Ue2MaterialChain.PackageName(ueMaterialRef);
        string shortName = L2Ue2MaterialChain.ShortName(ueMaterialRef);
        if (string.IsNullOrEmpty(shortName))
            return null;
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