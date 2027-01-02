using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Ensures Unity FBX submeshes still carry geometry for every UE2 Materials[] slot listed in the
/// exported collision index (empty material names are ignored).
/// </summary>
public static class L2Ue2StaticMeshFbxSlotGeometry
{
    public static void RequireNonEmptySlotsOrThrow(Mesh mesh, L2Ue2StaticMeshCollisionEntry entry, string meshRef)
    {
        if (mesh == null)
        {
            throw new ArgumentNullException(nameof(mesh));
        }
        if (entry == null)
        {
            throw new ArgumentNullException(nameof(entry));
        }
        if (string.IsNullOrEmpty(meshRef))
        {
            meshRef = entry.FullRef;
        }

        int slotCount = entry.Slots.Count;
        if (slotCount == 0)
        {
            return;
        }

        int subMeshCount = mesh.subMeshCount;
        if (subMeshCount != slotCount)
        {
            Debug.LogError(
                "[StaticMeshFbx] " + meshRef + " UE2 material slot count " + slotCount
                + " != Unity subMeshCount " + subMeshCount + " on mesh '" + mesh.name + "'");
            throw new InvalidDataException(
                "[StaticMeshFbx] " + meshRef + " UE2 material slot count " + slotCount
                + " != Unity subMeshCount " + subMeshCount);
        }

        var emptyNamed = new List<string>();
        for (int i = 0; i < slotCount; i++)
        {
            string matName = entry.Slots[i].MaterialName;
            if (string.IsNullOrEmpty(matName))
            {
                continue;
            }

            int triCount = mesh.GetTriangles(i).Length / 3;
            if (triCount == 0)
            {
                emptyNamed.Add("slot " + i + " (" + matName + ")");
            }
        }

        if (emptyNamed.Count == 0)
        {
            return;
        }

        string detail = string.Join(", ", emptyNamed);
        Debug.LogError(
            "[StaticMeshFbx] " + meshRef + " missing FBX geometry for UE2 material slot(s): " + detail);
        throw new InvalidDataException(
            "[StaticMeshFbx] " + meshRef + " missing FBX geometry for UE2 material slot(s): " + detail);
    }

    public static string ResourcesStaticMeshFbxPath(string packageFolder, string meshName) =>
        "Assets/Resources/Data/StaticMeshes/" + packageFolder + "/" + meshName + ".fbx";

    public static bool TryResolvePackageFolder(string package, out string folderName)
    {
        folderName = null;
        if (string.IsNullOrEmpty(package))
        {
            return false;
        }

        string root = Path.Combine(Application.dataPath, "Resources", "Data", "StaticMeshes");
        if (!Directory.Exists(root))
        {
            return false;
        }

        foreach (string dir in Directory.GetDirectories(root))
        {
            if (string.Equals(Path.GetFileName(dir), package, StringComparison.OrdinalIgnoreCase))
            {
                folderName = Path.GetFileName(dir);
                return true;
            }
        }

        return false;
    }
}