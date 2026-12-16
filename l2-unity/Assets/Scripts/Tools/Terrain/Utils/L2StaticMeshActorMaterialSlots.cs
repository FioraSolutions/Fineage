#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Resolves renderer material slots for a placed static mesh from its committed
/// umodel <c>StaticMesh/*.props.txt</c> Materials[] list (not FBX importer guesses).
/// </summary>
public static class L2StaticMeshActorMaterialSlots
{
    static readonly Regex MaterialSlotRe = new Regex(
        @"Material\s*=\s*(?:Texture|Shader|FinalBlend|Combiner|Material|TexPanner|TexOscillator|TexRotator|TexScaler)'(?<path>[^']+)'",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static void AssignMissingSlots(GameObject root, string meshFbxPath, string meshRef)
    {
        if (TryAssignKnownMissingPropsMesh(root, meshFbxPath, meshRef))
            return;
        string propsPath = ResolvePropsPath(meshFbxPath, meshRef);
        string propsText = File.ReadAllText(propsPath);
        var refs = ParseMaterialRefs(propsText);
        if (refs.Count == 0)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef + " props at " + propsPath
                + " has no Materials[] entries");
        }

        string meshPkg = Path.GetFileName(Path.GetDirectoryName(meshFbxPath) ?? "");
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            MeshRenderer mr = renderers[r];
            int submeshCount = refs.Count;
            for (int f = 0; f < meshFilters.Length; f++)
            {
                if (meshFilters[f].gameObject != mr.gameObject || meshFilters[f].sharedMesh == null)
                    continue;
                submeshCount = Mathf.Max(submeshCount, meshFilters[f].sharedMesh.subMeshCount);
                break;
            }

            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
                mats = new Material[submeshCount];
            else if (mats.Length < submeshCount)
            {
                var expanded = new Material[submeshCount];
                for (int i = 0; i < expanded.Length; i++)
                    expanded[i] = i < mats.Length ? mats[i] : null;
                mats = expanded;
            }
            bool changed = mr.sharedMaterials == null || mats.Length != mr.sharedMaterials.Length;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                    continue;
                string ueRef = i < refs.Count ? refs[i] : refs[refs.Count - 1];
                Material mat = ResolveMaterial(ueRef, meshPkg, meshRef, i);
                if (mat == null)
                {
                    throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                        + " is null; props Material='" + ueRef + "' did not resolve (mesh " + meshFbxPath
                        + ", props " + propsPath + ")");
                }
                mats[i] = mat;
                changed = true;
            }
            if (changed)
                mr.sharedMaterials = mats;
        }
    }

    static bool TryAssignKnownMissingPropsMesh(GameObject root, string meshFbxPath, string meshRef)
    {
        Material mat = null;
        if (string.Equals(meshRef, "FX_E_S.Flameset.Default_Flame01", StringComparison.Ordinal))
        {
            mat = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Resources/Data/Textures/FX_E_T/Materials/Default_Flame_Final.mat");
            if (mat == null)
            {
                throw new InvalidDataException("[StaticMesh] " + meshRef
                    + " missing StaticMesh/*.props.txt and retail material at "
                    + "Assets/Resources/Data/Textures/FX_E_T/Materials/Default_Flame_Final.mat");
            }
        }
        if (mat == null)
            return false;

        FillNullSlots(root, meshRef, mat);
        return true;
    }

    static void FillNullSlots(GameObject root, string meshRef, Material mat)
    {
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            MeshRenderer mr = renderers[r];
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0)
                continue;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                    continue;
                mats[i] = mat;
                changed = true;
            }
            if (changed)
                mr.sharedMaterials = mats;
        }
    }

    public static string ResolvePropsPath(string meshFbxPath, string meshRef)
    {
        string meshName = Path.GetFileNameWithoutExtension(meshFbxPath);
        string meshDir = Path.GetDirectoryName(meshFbxPath) ?? "";
        string staticMeshDir = Path.Combine(meshDir, "StaticMesh").Replace('\\', '/');
        if (!Directory.Exists(staticMeshDir))
        {
            throw new FileNotFoundException("[StaticMesh] " + meshRef + " has no StaticMesh props folder at "
                + staticMeshDir + " (mesh " + meshFbxPath + ")");
        }

        string primary = Path.Combine(staticMeshDir, meshName + ".props.txt").Replace('\\', '/');
        if (File.Exists(primary))
            return primary;

        string suffix01 = Path.Combine(staticMeshDir, meshName + "01.props.txt").Replace('\\', '/');
        if (File.Exists(suffix01))
            return suffix01;

        if (meshName.Length > 2 && char.IsDigit(meshName[meshName.Length - 2]) && meshName[meshName.Length - 1] == '1')
        {
            string trimmed = meshName.Substring(0, meshName.Length - 1);
            string trim01 = Path.Combine(staticMeshDir, trimmed + "01.props.txt").Replace('\\', '/');
            if (File.Exists(trim01))
                return trim01;
        }

        string[] matches = Directory.GetFiles(staticMeshDir, meshName + "*.props.txt");
        if (matches.Length == 1)
            return matches[0].Replace('\\', '/');
        if (matches.Length > 1)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef + " ambiguous props files under " + staticMeshDir
                + " for mesh basename '" + meshName + "': " + string.Join(", ", matches));
        }

        throw new FileNotFoundException("[StaticMesh] " + meshRef + " missing props at " + staticMeshDir + "/"
            + meshName + ".props.txt (or " + meshName + "01.props.txt); mesh " + meshFbxPath, primary);
    }

    public static List<string> ParseMaterialRefs(string propsText)
    {
        var refs = new List<string>();
        foreach (Match m in MaterialSlotRe.Matches(propsText))
            refs.Add(m.Groups["path"].Value);
        return refs;
    }

    static Material ResolveMaterial(string uePath, string meshPackageFolder, string meshRef, int slot)
    {
        string shortName = L2Ue2MaterialChain.ShortName(uePath);
        if (string.IsNullOrEmpty(shortName))
            throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + slot + ": empty material path");

        string texPkg = TexturePackageForMeshPackage(meshPackageFolder);
        string[] candidates =
        {
            "Assets/Resources/Data/Textures/" + texPkg + "/Materials/" + shortName + ".mat",
            "Assets/Resources/Data/StaticMeshes/" + meshPackageFolder + "/Materials/" + shortName + ".mat",
        };
        string fromUtils = TextureUtils.GetMaterialPath(uePath);
        if (!string.IsNullOrEmpty(fromUtils))
            candidates = Prepend(candidates, fromUtils);

        string pkg = L2Ue2MaterialChain.PackageName(uePath);
        if (!string.IsNullOrEmpty(pkg) && !pkg.Equals(texPkg, StringComparison.OrdinalIgnoreCase))
            candidates = Prepend(candidates, "Assets/Resources/Data/Textures/" + pkg + "/Materials/" + shortName + ".mat");

        for (int i = 0; i < candidates.Length; i++)
        {
            if (string.IsNullOrEmpty(candidates[i]))
                continue;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(candidates[i]);
            if (m != null)
                return m;
        }

        return null;
    }

    static string TexturePackageForMeshPackage(string meshPkg)
    {
        if (string.IsNullOrEmpty(meshPkg))
            return meshPkg;
        if (meshPkg.EndsWith("_S", StringComparison.OrdinalIgnoreCase))
            return meshPkg.Substring(0, meshPkg.Length - 2) + "_T";
        if (meshPkg.EndsWith("_US", StringComparison.OrdinalIgnoreCase))
            return meshPkg.Substring(0, meshPkg.Length - 3) + "_TX";
        return meshPkg;
    }

    static string[] Prepend(string[] rest, string first)
    {
        var list = new List<string> { first };
        for (int i = 0; i < rest.Length; i++)
        {
            if (!rest[i].Equals(first, StringComparison.OrdinalIgnoreCase))
                list.Add(rest[i]);
        }
        return list.ToArray();
    }
}
#endif