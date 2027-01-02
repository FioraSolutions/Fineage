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
                int noneSlot = FindNextUnusedUe2SlotByName(ueMaterialNames, string.Empty, used);
                if (noneSlot < 0)
                    noneSlot = FindFirstUnusedUe2Slot(used);
                if (noneSlot < 0 && u < ueMaterialNames.Count && !used[u])
                    noneSlot = u;
                if (noneSlot < 0)
                {
                    throw new InvalidDataException(
                        "[StaticMesh] " + ownerId + ": Unity submesh " + u
                        + " has null material (cannot align to UE2 Materials[])");
                }
                used[noneSlot] = true;
                mapped[u] = noneSlot;
                continue;
            }
            string baseName = L2TwoSidedMaterials.BaseName(mat.name);
            int ueSlot = FindNextUnusedUe2SlotByName(ueMaterialNames, baseName, used);
            if (ueSlot < 0)
            {
                // FBX import can duplicate a material on several submeshes while UE2 lists one slot.
                ueSlot = FindFirstUe2SlotByName(ueMaterialNames, baseName);
            }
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

    static int FindFirstUnusedUe2Slot(bool[] used)
    {
        for (int j = 0; j < used.Length; j++)
        {
            if (!used[j])
                return j;
        }
        return -1;
    }

    static int FindFirstUe2SlotByName(IReadOnlyList<string> ueMaterialNames, string baseName)
    {
        for (int j = 0; j < ueMaterialNames.Count; j++)
        {
            string slotName = ueMaterialNames[j];
            if (string.IsNullOrEmpty(baseName))
            {
                if (string.IsNullOrEmpty(slotName))
                    return j;
                continue;
            }
            if (string.IsNullOrEmpty(slotName))
                continue;
            if (string.Equals(slotName, baseName, StringComparison.OrdinalIgnoreCase))
                return j;
        }
        return -1;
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
            if (string.IsNullOrEmpty(baseName))
            {
                if (string.IsNullOrEmpty(slotName))
                    return j;
                continue;
            }
            if (string.IsNullOrEmpty(slotName))
                continue;
            if (string.Equals(slotName, baseName, StringComparison.OrdinalIgnoreCase))
                return j;
        }
        return -1;
    }
}