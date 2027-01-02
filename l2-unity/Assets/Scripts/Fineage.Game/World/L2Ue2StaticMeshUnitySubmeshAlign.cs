using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Maps Unity mesh submeshes onto UE2 StaticMesh Materials[] indices when FBX/Unity import
/// omits empty material slots (0 triangles) or merges duplicate material names.
/// </summary>
public static class L2Ue2StaticMeshUnitySubmeshAlign
{
    public static int[] MapUnitySubmeshesToUe2SlotIndices(
        IReadOnlyList<string> ueMaterialNames,
        Material[] unityMaterials,
        int unitySubMeshCount,
        string ownerId)
    {
        if (ueMaterialNames == null || ueMaterialNames.Count == 0)
        {
            throw new ArgumentException(
                "[StaticMesh] " + ownerId + ": UE2 Materials[] is empty", nameof(ueMaterialNames));
        }
        if (unitySubMeshCount <= 0)
        {
            throw new ArgumentException(
                "[StaticMesh] " + ownerId + ": unity submesh count must be positive",
                nameof(unitySubMeshCount));
        }

        var mapped = new int[unitySubMeshCount];
        if (ueMaterialNames.Count == unitySubMeshCount)
        {
            for (int i = 0; i < unitySubMeshCount; i++)
                mapped[i] = i;
            return mapped;
        }

        var dedupedSlotIndices = TryBuildDedupedSlotOrder(ueMaterialNames);
        if (dedupedSlotIndices.Count == unitySubMeshCount)
        {
            for (int i = 0; i < unitySubMeshCount; i++)
                mapped[i] = dedupedSlotIndices[i];
            return mapped;
        }

        if (TryMapBySkippingEmptyUe2Slots(ueMaterialNames, unitySubMeshCount, mapped)
            && MappingMatchesMaterialNames(ueMaterialNames, unityMaterials, mapped))
            return mapped;

        if (unityMaterials == null || unityMaterials.Length != unitySubMeshCount)
        {
            throw new InvalidDataException(
                "[StaticMesh] " + ownerId + ": UE2 Materials[] count " + ueMaterialNames.Count
                + " != Unity submesh count " + unitySubMeshCount
                + " and renderer materials do not match subMeshCount");
        }

        var used = new bool[ueMaterialNames.Count];
        for (int u = 0; u < unitySubMeshCount; u++)
        {
            Material mat = unityMaterials[u];
            if (mat == null)
            {
                throw new InvalidDataException(
                    "[StaticMesh] " + ownerId + ": Unity submesh " + u
                    + " has null material (cannot align to UE2 Materials[])");
            }
            string baseName = L2TwoSidedMaterials.BaseName(mat.name);
            int ueSlot = ResolveUe2SlotForUnityMaterial(ueMaterialNames, baseName, used);
            if (ueSlot < 0)
            {
                throw new InvalidDataException(
                    "[StaticMesh] " + ownerId + ": Unity submesh " + u + " material '" + baseName
                    + "' has no matching UE2 Materials[] slot ("
                    + ueMaterialNames.Count + " UE2 slots vs " + unitySubMeshCount + " Unity submeshes)");
            }
            used[ueSlot] = true;
            mapped[u] = ueSlot;
        }
        return mapped;
    }

    /// <summary>
    /// UE2 may keep <c>Material=None</c> slots with 0 triangles; Unity FBX import drops them while
    /// retail props keep the full Materials[] size. Map Unity submesh <c>i</c> to the <c>i</c>th
    /// non-empty UE2 slot when counts match after removing only empty names (not named empty slots).
    /// </summary>
    internal static bool TryMapBySkippingEmptyUe2Slots(
        IReadOnlyList<string> ueMaterialNames,
        int unitySubMeshCount,
        int[] mapped)
    {
        if (ueMaterialNames == null || mapped == null || mapped.Length != unitySubMeshCount)
            return false;

        int empty = 0;
        for (int i = 0; i < ueMaterialNames.Count; i++)
        {
            if (string.IsNullOrEmpty(ueMaterialNames[i]))
                empty++;
        }

        if (ueMaterialNames.Count - empty != unitySubMeshCount)
            return false;

        int u = 0;
        for (int i = 0; i < ueMaterialNames.Count; i++)
        {
            if (string.IsNullOrEmpty(ueMaterialNames[i]))
                continue;
            mapped[u++] = i;
        }

        return u == unitySubMeshCount;
    }

    internal static bool MappingMatchesMaterialNames(
        IReadOnlyList<string> ueMaterialNames,
        Material[] unityMaterials,
        int[] mapped)
    {
        if (ueMaterialNames == null || unityMaterials == null || mapped == null)
            return false;
        if (unityMaterials.Length != mapped.Length)
            return false;

        for (int u = 0; u < mapped.Length; u++)
        {
            int ueSlot = mapped[u];
            if (ueSlot < 0 || ueSlot >= ueMaterialNames.Count)
                return false;
            string ueName = ueMaterialNames[ueSlot];
            if (string.IsNullOrEmpty(ueName))
                return false;
            Material mat = unityMaterials[u];
            if (mat == null)
                return false;
            string baseName = L2TwoSidedMaterials.BaseName(mat.name);
            if (!string.Equals(baseName, ueName, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    static List<int> TryBuildDedupedSlotOrder(IReadOnlyList<string> ueMaterialNames)
    {
        var deduped = new List<int>(ueMaterialNames.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < ueMaterialNames.Count; i++)
        {
            string name = ueMaterialNames[i];
            if (string.IsNullOrEmpty(name))
            {
                deduped.Add(i);
                continue;
            }
            if (seen.Contains(name))
                continue;
            seen.Add(name);
            deduped.Add(i);
        }
        return deduped;
    }

    static int ResolveUe2SlotForUnityMaterial(
        IReadOnlyList<string> ueMaterialNames,
        string baseName,
        bool[] used)
    {
        if (TryParseFbxImportMaterialSlotIndex(baseName, out int idx)
            && idx < ueMaterialNames.Count
            && !used[idx]
            && IsFbxMaterialIndexSlotCompatible(ueMaterialNames, baseName, idx))
            return idx;

        return FindNextUnusedUe2SlotByName(ueMaterialNames, baseName, used);
    }

    /// <summary>
    /// FBX names empty UE2 slots <c>material_N</c>; do not steal index N when retail Materials[N] is a
    /// different named slot still needed by another Unity submesh.
    /// </summary>
    internal static bool IsFbxMaterialIndexSlotCompatible(
        IReadOnlyList<string> ueMaterialNames,
        string fbxBaseName,
        int idx)
    {
        if (idx < 0 || idx >= ueMaterialNames.Count)
            return false;
        string ueName = ueMaterialNames[idx];
        if (string.IsNullOrEmpty(ueName))
            return true;
        if (string.Equals(ueName, fbxBaseName, StringComparison.OrdinalIgnoreCase))
            return true;
        const string prefix = "material_";
        if (fbxBaseName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(fbxBaseName.Substring(prefix.Length), out int parsed)
            && parsed == idx
            && string.Equals(ueName, "material_" + idx, StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    /// <summary>
    /// umodel/Blender name empty UE2 material sections <c>material_N</c> when the slot still carries triangles.
    /// FBX import preserves that index in the material asset name; map to UE2 Materials[N].
    /// </summary>
    internal static bool TryParseFbxImportMaterialSlotIndex(string baseName, out int slotIndex)
    {
        slotIndex = -1;
        if (string.IsNullOrEmpty(baseName))
            return false;
        const string prefix = "material_";
        if (!baseName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;
        string suffix = baseName.Substring(prefix.Length);
        if (!int.TryParse(suffix, out slotIndex) || slotIndex < 0)
            return false;
        return true;
    }

    static int FindNextUnusedUe2SlotByName(
        IReadOnlyList<string> ueMaterialNames,
        string baseName,
        bool[] used)
    {
        for (int j = 0; j < ueMaterialNames.Count; j++)
        {
            if (used[j])
                continue;
            string slotName = ueMaterialNames[j];
            if (string.IsNullOrEmpty(slotName))
                continue;
            if (string.Equals(slotName, baseName, StringComparison.OrdinalIgnoreCase))
                return j;
        }
        return -1;
    }
}