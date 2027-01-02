using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fills FBX URP Lit placeholders (or null slots) with committed world materials before
/// <see cref="L2Ue2StaticMeshUnitySubmeshAlign"/> maps Unity submeshes onto UE2 Materials[] indices.
/// </summary>
public static class L2StaticMeshUe2SubmeshMaterialBootstrap
{
    public static void BootstrapPlaceholderMaterials(
        string ownerId,
        string meshPackageFolder,
        IReadOnlyList<string> ueSlotShortNames,
        Material[] unityMaterials,
        int unitySubmeshCount)
    {
        if (unityMaterials == null || unitySubmeshCount <= 0 || ueSlotShortNames == null)
            return;
        if (!AnyReplaceableSlot(unityMaterials))
            return;

        for (int u = 0; u < unitySubmeshCount && u < unityMaterials.Length; u++)
        {
            if (!L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(unityMaterials[u]))
                continue;
            string shortName = ResolveUeShortNameForPlaceholder(ownerId, u, ueSlotShortNames, unityMaterials[u]);
            if (string.IsNullOrEmpty(shortName))
                continue;
            if (TryLoadCommittedShortName(meshPackageFolder, shortName, out Material committed))
                unityMaterials[u] = committed;
        }
    }

    public static void BootstrapPlaceholderMaterials(
        string ownerId,
        string meshPackageFolder,
        IReadOnlyList<string> propsMaterialRefs,
        string[] ueSlotShortNames,
        Material[] unityMaterials,
        int unitySubmeshCount)
    {
        if (propsMaterialRefs == null || ueSlotShortNames == null)
            return;
        if (ueSlotShortNames.Length != propsMaterialRefs.Count)
        {
            Debug.LogError(
                "[StaticMesh] " + ownerId + " props Materials[] count " + propsMaterialRefs.Count
                + " != UE slot name count " + ueSlotShortNames.Length);
            return;
        }

        if (!AnyReplaceableSlot(unityMaterials))
            return;

        for (int u = 0; u < unitySubmeshCount && u < unityMaterials.Length; u++)
        {
            if (!L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(unityMaterials[u]))
                continue;
            string propsUeRef = ResolvePropsRefForPlaceholder(ownerId, u, propsMaterialRefs, unityMaterials[u]);
            if (string.IsNullOrEmpty(propsUeRef))
                continue;
            Material committed = L2StaticMeshCommittedMatBinding.LoadCommittedMaterial(propsUeRef, meshPackageFolder);
            if (committed != null)
                unityMaterials[u] = committed;
        }
    }

    static string ResolveUeShortNameForPlaceholder(
        string ownerId,
        int unitySubmeshIndex,
        IReadOnlyList<string> ueSlotShortNames,
        Material unityMaterial)
    {
        if (unityMaterial != null)
        {
            string baseName = L2TwoSidedMaterials.BaseName(unityMaterial.name);
            if (!string.IsNullOrEmpty(baseName))
            {
                for (int j = 0; j < ueSlotShortNames.Count; j++)
                {
                    string slotName = ueSlotShortNames[j];
                    if (string.IsNullOrEmpty(slotName))
                        continue;
                    if (string.Equals(slotName, baseName, StringComparison.OrdinalIgnoreCase))
                        return slotName;
                }

                Debug.LogError(
                    "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
                    + " placeholder material '" + baseName + "' has no matching UE2 Materials[] slot name");
                return null;
            }

            Debug.LogWarning(
                "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
                + " has replaceable material without a name; falling back to UE2 Materials[] index "
                + unitySubmeshIndex);
        }

        if (unitySubmeshIndex < ueSlotShortNames.Count)
            return ueSlotShortNames[unitySubmeshIndex];
        Debug.LogError(
            "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
            + " cannot bootstrap alignment: UE2 Materials[] has only " + ueSlotShortNames.Count + " slots");
        return null;
    }

    static string ResolvePropsRefForPlaceholder(
        string ownerId,
        int unitySubmeshIndex,
        IReadOnlyList<string> propsMaterialRefs,
        Material unityMaterial)
    {
        if (unityMaterial != null)
        {
            string baseName = L2TwoSidedMaterials.BaseName(unityMaterial.name);
            if (!string.IsNullOrEmpty(baseName))
            {
                for (int j = 0; j < propsMaterialRefs.Count; j++)
                {
                    if (string.IsNullOrEmpty(propsMaterialRefs[j]))
                        continue;
                    string slotName = L2Ue2MaterialChain.ShortName(propsMaterialRefs[j]);
                    if (string.Equals(slotName, baseName, StringComparison.OrdinalIgnoreCase))
                        return propsMaterialRefs[j];
                }

                Debug.LogError(
                    "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
                    + " placeholder material '" + baseName + "' has no matching UE2 Materials[] slot name");
                return null;
            }

            Debug.LogWarning(
                "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
                + " has replaceable material without a name; falling back to props Materials[] index "
                + unitySubmeshIndex);
        }

        if (unitySubmeshIndex < propsMaterialRefs.Count)
            return propsMaterialRefs[unitySubmeshIndex];
        Debug.LogError(
            "[StaticMesh] " + ownerId + " Unity submesh " + unitySubmeshIndex
            + " cannot bootstrap alignment: props Materials[] has only " + propsMaterialRefs.Count + " entries");
        return null;
    }

    static bool AnyReplaceableSlot(Material[] unityMaterials)
    {
        if (unityMaterials == null)
            return false;
        for (int i = 0; i < unityMaterials.Length; i++)
        {
            if (L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(unityMaterials[i]))
                return true;
        }

        return false;
    }

    static bool TryLoadCommittedShortName(string meshPackageFolder, string shortName, out Material material)
    {
        material = null;
        if (string.IsNullOrEmpty(shortName))
            return false;
        if (L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage(shortName, meshPackageFolder, out string pkg)
            && L2StaticMeshCommittedMatBinding.TryLoadCommittedWorldMaterial(pkg, shortName, out material))
            return true;
        return L2StaticMeshCommittedMatBinding.TryLoadCommittedWorldMaterial(meshPackageFolder, shortName, out material);
    }
}