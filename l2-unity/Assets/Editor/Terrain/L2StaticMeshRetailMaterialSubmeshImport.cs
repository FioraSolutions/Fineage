#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity FBX import can merge material sections with no triangles; retail UE2 props still
/// declare the full Materials[N] table. Expand imported meshes to one submesh per props slot.
/// </summary>
public sealed class L2StaticMeshRetailMaterialSubmeshImport : AssetPostprocessor
{
    static readonly Regex MaterialSlotRe = new Regex(
        @"Material\s*=\s*(?:None|(?:Texture|Shader|FinalBlend|Combiner|Material|TexPanner|TexOscillator|TexRotator|TexScaler)'[^']+')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    void OnPostprocessModel(GameObject root)
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.Contains("/Resources/Data/StaticMeshes/", StringComparison.Ordinal))
            return;

        string meshName = Path.GetFileNameWithoutExtension(path);
        string packageDir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
        string propsPath = Path.Combine(packageDir, "StaticMesh", meshName + ".props.txt").Replace('\\', '/');
        if (!File.Exists(propsPath))
            return;

        string propsText = File.ReadAllText(propsPath);
        int retailSlotCount = CountPropsMaterialSlots(propsText);
        int namedRetailSlots = CountNamedPropsMaterialSlots(propsText);
        if (retailSlotCount <= 1)
            return;

        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null)
                continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            ExpandMeshToRetailSlotCount(mf.sharedMesh, mr, retailSlotCount, namedRetailSlots, path);
        }
    }

    internal static int CountPropsMaterialSlots(string propsText)
    {
        return MaterialSlotRe.Matches(propsText).Count;
    }

    internal static int CountNamedPropsMaterialSlots(string propsText)
    {
        int named = 0;
        foreach (Match m in MaterialSlotRe.Matches(propsText))
        {
            string chunk = m.Value;
            if (chunk.IndexOf("Material = None", StringComparison.OrdinalIgnoreCase) >= 0
                || chunk.IndexOf("Material=None", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            named++;
        }
        return named;
    }

    internal static void ExpandMeshToRetailSlotCount(
        Mesh mesh,
        MeshRenderer renderer,
        int retailSlotCount,
        int namedRetailSlots,
        string contextPath)
    {
        if (mesh == null || retailSlotCount <= 1)
            return;
        int current = mesh.subMeshCount;
        if (current >= retailSlotCount)
            return;

        int rendererMatCount = 0;
        if (renderer != null && renderer.sharedMaterials != null)
            rendererMatCount = renderer.sharedMaterials.Length;
        bool mergedSingleSection = current == 1 && namedRetailSlots >= 2 && retailSlotCount == namedRetailSlots;
        bool droppedEmptySlots = rendererMatCount == retailSlotCount && current < rendererMatCount;
        if (!mergedSingleSection && !droppedEmptySlots)
            return;

        var triangleBuckets = new List<int>[retailSlotCount];
        for (int i = 0; i < retailSlotCount; i++)
            triangleBuckets[i] = new List<int>();

        for (int s = 0; s < current; s++)
        {
            int[] tris = mesh.GetTriangles(s);
            int target = ResolveTargetSubmesh(renderer, mesh, s, current, retailSlotCount);
            triangleBuckets[target].AddRange(tris);
        }

        mesh.subMeshCount = retailSlotCount;
        for (int s = 0; s < retailSlotCount; s++)
            mesh.SetTriangles(triangleBuckets[s].ToArray(), s, true);

        if (renderer != null)
        {
            Material[] importMats = renderer.sharedMaterials;
            if (importMats == null)
            {
                throw new InvalidDataException(
                    "[StaticMesh] " + contextPath + " mesh '" + mesh.name
                    + "': no import materials while expanding to " + retailSlotCount + " retail slots");
            }

            if (importMats.Length > retailSlotCount)
            {
                throw new InvalidDataException(
                    "[StaticMesh] " + contextPath + " mesh '" + mesh.name
                    + "': import material count " + importMats.Length
                    + " > retail Materials[] count " + retailSlotCount
                    + " after submesh expansion");
            }

            if (importMats.Length < retailSlotCount)
            {
                var expanded = new Material[retailSlotCount];
                for (int i = 0; i < retailSlotCount; i++)
                    expanded[i] = i < importMats.Length ? importMats[i] : null;
                renderer.sharedMaterials = expanded;
            }
        }

        Debug.Log(
            "[StaticMesh] expanded "
            + mesh.name
            + " subMeshCount "
            + current
            + " -> "
            + retailSlotCount
            + " ("
            + contextPath
            + ")");
    }

    static int ResolveTargetSubmesh(
        MeshRenderer renderer,
        Mesh mesh,
        int sourceSubmesh,
        int sourceSubmeshCount,
        int retailSlotCount)
    {
        if (renderer != null && renderer.sharedMaterials != null)
        {
            Material[] mats = renderer.sharedMaterials;
            if (sourceSubmesh < mats.Length && mats[sourceSubmesh] != null)
            {
                string baseName = L2TwoSidedMaterials.BaseName(mats[sourceSubmesh].name);
                for (int i = 0; i < mats.Length && i < retailSlotCount; i++)
                {
                    if (mats[i] == null)
                        continue;
                    if (string.Equals(
                            L2TwoSidedMaterials.BaseName(mats[i].name),
                            baseName,
                            StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }

            if (sourceSubmeshCount == 1 && mats.Length == retailSlotCount)
            {
                for (int i = retailSlotCount - 1; i >= 0; i--)
                {
                    if (mats[i] != null)
                        return i;
                }
            }
        }

        if (sourceSubmeshCount == 1 && retailSlotCount > 1)
        {
            if (renderer != null && renderer.sharedMaterials != null)
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = retailSlotCount - 1; i >= 0; i--)
                {
                    if (i < mats.Length && mats[i] != null)
                        return i;
                }
            }
            return retailSlotCount - 1;
        }

        return Mathf.Clamp(sourceSubmesh, 0, retailSlotCount - 1);
    }

    /// <summary>Unity -batchmode -executeMethod L2StaticMeshRetailMaterialSubmeshImport.RunReimportCli</summary>
    public static void RunReimportCli()
    {
        string[] paths =
        {
            "Assets/Resources/Data/StaticMeshes/Oren_sporesea_S/mush_piece_04.fbx",
            "Assets/Resources/Data/StaticMeshes/Oren_ded_s/wall_deco_09.fbx",
            "Assets/Resources/Data/StaticMeshes/Quest_worldcamp_S/Worldcamp_orc03.fbx",
            "Assets/Resources/Data/StaticMeshes/Dion_SV_S/DS_Wall_obj.fbx",
        };
        for (int i = 0; i < paths.Length; i++)
            AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
#endif