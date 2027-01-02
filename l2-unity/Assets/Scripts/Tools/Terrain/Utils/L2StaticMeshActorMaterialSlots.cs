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
        @"Material\s*=\s*(?<none>None|(?:Texture|Shader|FinalBlend|Combiner|Material|TexPanner|TexOscillator|TexRotator|TexScaler)'(?<path>[^']+)')",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static void AssignMissingSlots(GameObject root, string meshFbxPath, string meshRef) =>
        AssignMissingSlots(root, meshFbxPath, meshRef, null);

    public static void AssignMissingSlots(
        GameObject root,
        string meshFbxPath,
        string meshRef,
        IReadOnlyDictionary<int, string> actorSkinOverrides)
    {
        string propsPath = ResolvePropsPath(meshFbxPath, meshRef);
        string propsText = File.ReadAllText(propsPath);
        var refs = NormalizeMaterialRefsForMesh(ParseMaterialRefs(propsText));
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
            int submeshCount = -1;
            Mesh sharedMesh = null;
            for (int f = 0; f < meshFilters.Length; f++)
            {
                if (meshFilters[f].gameObject != mr.gameObject || meshFilters[f].sharedMesh == null)
                    continue;
                sharedMesh = meshFilters[f].sharedMesh;
                submeshCount = sharedMesh.subMeshCount;
                break;
            }
            if (submeshCount < 0)
            {
                throw new InvalidDataException("[StaticMesh] " + meshRef + " has no MeshFilter/sharedMesh on renderer "
                    + mr.gameObject.name);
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
            else if (mats.Length > submeshCount)
            {
                for (int i = submeshCount; i < mats.Length; i++)
                {
                    if (mats[i] != null)
                    {
                        throw new InvalidDataException("[StaticMesh] " + meshRef + " renderer "
                            + mr.gameObject.name + " has " + mats.Length + " materials but mesh subMeshCount is "
                            + submeshCount + "; extra slot " + i + " is non-null (would be dropped)");
                    }
                }

                var trimmed = new Material[submeshCount];
                Array.Copy(mats, trimmed, submeshCount);
                mats = trimmed;
            }

            string[] ueSlotNames = BuildUe2SlotNamesFromPropsRefs(refs);
            Material[] alignMats = MaterialsForSubmeshAlignment(mats, meshFbxPath, submeshCount, meshRef);
            int[] submeshToUeSlot = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
                ueSlotNames,
                alignMats,
                submeshCount,
                meshRef);

            bool changed = mr.sharedMaterials == null || mr.sharedMaterials.Length != submeshCount;
            for (int i = 0; i < submeshCount; i++)
            {
                string propsUeRef = refs[submeshToUeSlot[i]];
                string overrideUeRef = null;
                bool hasActorOverride = actorSkinOverrides != null
                    && actorSkinOverrides.TryGetValue(i, out overrideUeRef)
                    && !string.IsNullOrEmpty(overrideUeRef);

                if (hasActorOverride)
                {
                    Material overrideMat = ResolveMaterial(overrideUeRef, meshPkg, meshRef, i);
                    if (overrideMat == null)
                    {
                        throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                            + " actor Skins(" + i + ")='" + overrideUeRef + "' did not resolve (mesh " + meshFbxPath
                            + ", props " + propsPath + ")");
                    }
                    if (mats[i] != overrideMat)
                    {
                        mats[i] = overrideMat;
                        changed = true;
                    }
                    L2StaticMeshCommittedMatBinding.RequireTreeLeafShader(mats[i], meshRef, i, overrideUeRef);
                    continue;
                }

                if (propsUeRef == null)
                {
                    // Unused None padding is 0 triangles (#2726). Retail may also keep None on slots
                    // that still have geometry (umodel PSK material_N); those keep the importer fork.
                    if (sharedMesh != null
                        && i < sharedMesh.subMeshCount
                        && sharedMesh.GetIndexCount(i) > 0)
                    {
                        if (mats[i] == null
                            && TryLoadUe2NoneSlotImporterFork(meshPkg, submeshToUeSlot[i], out Material noneFork))
                        {
                            mats[i] = noneFork;
                            changed = true;
                            continue;
                        }

                        if (L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(mats[i]))
                        {
                            if (L2StaticMeshCommittedMatBinding.IsUe2NoneMaterialSlotImporterFork(
                                    mats[i], submeshToUeSlot[i]))
                                continue;
                            if (L2StaticMeshCommittedMatBinding.TryGetShaderMaterialName(
                                    mats[i], null, out string noneForkStem)
                                && noneForkStem.StartsWith("material_", StringComparison.OrdinalIgnoreCase))
                                continue;
                            throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                                + " has " + sharedMesh.GetIndexCount(i) + " indices but UE2 Materials[] is None"
                                + " (mesh " + meshFbxPath + ", props " + propsPath + ")");
                        }
                    }

                    if (mats[i] == null)
                    {
                        throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                            + " props Material=None but renderer has no material (mesh " + meshFbxPath + ")");
                    }
                    continue;
                }

                Material committed = L2StaticMeshCommittedMatBinding.LoadCommittedMaterial(propsUeRef, meshPkg);
                if (committed != null)
                {
                    if (mats[i] != committed)
                    {
                        mats[i] = committed;
                        changed = true;
                    }
                    L2StaticMeshCommittedMatBinding.RequireTreeLeafShader(mats[i], meshRef, i, propsUeRef);
                    continue;
                }

                if (!L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(mats[i]))
                {
                    L2StaticMeshCommittedMatBinding.RequireTreeLeafShader(mats[i], meshRef, i, propsUeRef);
                    continue;
                }

                Material mat = ResolveMaterial(propsUeRef, meshPkg, meshRef, i);
                if (mat == null)
                {
                    throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                        + " props Material='" + propsUeRef + "' did not resolve (mesh " + meshFbxPath
                        + ", props " + propsPath + ")");
                }
                mats[i] = mat;
                changed = true;
                L2StaticMeshCommittedMatBinding.RequireTreeLeafShader(mats[i], meshRef, i, propsUeRef);
            }

            for (int i = 0; i < submeshCount; i++)
            {
                string propsUeRef = refs[submeshToUeSlot[i]];
                if (propsUeRef == null)
                    continue;
                if (mats[i] == null)
                {
                    throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + i
                        + " is null after AssignMissingSlots but retail props Material='" + propsUeRef
                        + "' (subMeshCount=" + submeshCount + ", mesh " + meshFbxPath + ")");
                }
            }

            if (changed || mr.sharedMaterials == null || mr.sharedMaterials.Length != submeshCount)
                mr.sharedMaterials = mats;
        }
    }

    public static string ResolvePropsPath(string meshFbxPath, string meshRef)
    {
        string meshName = Path.GetFileNameWithoutExtension(meshFbxPath);
        string meshDir = Path.GetDirectoryName(meshFbxPath) ?? "";
        string committedDir = Path.Combine(meshDir, "StaticMesh").Replace('\\', '/');
        // Shipped Meta/StaticMesh props are lossless retail slot lists. umodel's per-export
        // .props.txt can over-count Materials (e.g. whole-package bleed); never prefer that over committed.
        if (TryResolvePropsInDir(committedDir, meshName, meshRef, out string propsPath))
            return propsPath;

        if (TryResolvePropsFromUModelExport(meshRef, meshName, out propsPath))
            return propsPath;

        throw new FileNotFoundException("[StaticMesh] " + meshRef + " has no StaticMesh props under "
            + committedDir + " or UModel export root (mesh " + meshFbxPath + ")");
    }

    static bool TryResolvePropsFromUModelExport(string meshRef, string meshName, out string propsPath)
    {
        propsPath = null;
        string exportRoot = L2InterludeClientSettings.UModelExportRoot;
        if (string.IsNullOrWhiteSpace(exportRoot) || string.IsNullOrEmpty(meshRef))
            return false;

        string[] parts = meshRef.Split('.');
        if (parts.Length < 2)
            return false;

        string pkg = parts[0];
        string exportPkgDir = Path.Combine(exportRoot, pkg).Replace('\\', '/');
        if (!Directory.Exists(exportPkgDir))
        {
            foreach (string child in Directory.GetDirectories(exportRoot))
            {
                if (string.Equals(Path.GetFileName(child), pkg, StringComparison.OrdinalIgnoreCase))
                {
                    exportPkgDir = child.Replace('\\', '/');
                    break;
                }
            }
        }

        string exportStaticMeshDir = Path.Combine(exportPkgDir, "StaticMesh").Replace('\\', '/');
        string exportMeshName = parts[parts.Length - 1];
        return TryResolvePropsInDir(exportStaticMeshDir, exportMeshName, meshRef, out propsPath)
            || (exportMeshName != meshName
                && TryResolvePropsInDir(exportStaticMeshDir, meshName, meshRef, out propsPath));
    }

    static bool TryResolvePropsInDir(string staticMeshDir, string meshName, string meshRef, out string propsPath)
    {
        propsPath = null;
        if (!Directory.Exists(staticMeshDir))
            return false;

        string primary = Path.Combine(staticMeshDir, meshName + ".props.txt").Replace('\\', '/');
        if (File.Exists(primary))
        {
            propsPath = primary;
            return true;
        }

        string suffix01 = Path.Combine(staticMeshDir, meshName + "01.props.txt").Replace('\\', '/');
        if (File.Exists(suffix01))
        {
            propsPath = suffix01;
            return true;
        }

        if (meshName.Length > 2 && char.IsDigit(meshName[meshName.Length - 2]) && meshName[meshName.Length - 1] == '1')
        {
            string trimmed = meshName.Substring(0, meshName.Length - 1);
            string trim01 = Path.Combine(staticMeshDir, trimmed + "01.props.txt").Replace('\\', '/');
            if (File.Exists(trim01))
            {
                propsPath = trim01;
                return true;
            }
        }

        string[] matches = Directory.GetFiles(staticMeshDir, meshName + "*.props.txt");
        if (matches.Length == 1)
        {
            propsPath = matches[0].Replace('\\', '/');
            return true;
        }

        if (matches.Length > 1)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef + " ambiguous props files under " + staticMeshDir
                + " for mesh basename '" + meshName + "': " + string.Join(", ", matches));
        }

        return false;
    }

    public static List<string> ParseMaterialRefs(string propsText)
    {
        var refs = new List<string>();
        foreach (Match m in MaterialSlotRe.Matches(propsText))
        {
            if (m.Groups["none"].Success && m.Groups["none"].Value.Equals("None", StringComparison.OrdinalIgnoreCase))
                refs.Add(null);
            else
                refs.Add(m.Groups["path"].Value);
        }
        return refs;
    }

    /// <summary>
    /// UE2 StaticMesh props often declare Materials[N] with <c>None</c> padding while the exported mesh
    /// is a single render submesh. Collapse to one slot only when there is exactly one non-None material.
    /// </summary>
    /// <summary>
    /// Blender FBX export can drop trailing submeshes; retail props still list the full Materials[N] array.
    /// Assign the first <paramref name="submeshCount"/> slots (trailing entries are unused geometry).
    /// </summary>
    public static List<string> TrimRefsToSubmeshCount(List<string> refs, int submeshCount)
    {
        if (refs == null || submeshCount <= 0 || refs.Count <= submeshCount)
            return refs;
        return refs.GetRange(0, submeshCount);
    }

    public static string[] BuildUe2SlotNamesFromPropsRefs(List<string> refs)
    {
        var names = new string[refs.Count];
        for (int i = 0; i < refs.Count; i++)
        {
            if (string.IsNullOrEmpty(refs[i]))
            {
                names[i] = string.Empty;
                continue;
            }
            names[i] = L2Ue2MaterialChain.ShortName(refs[i]) ?? string.Empty;
        }
        return names;
    }

    public static List<string> MapPropsRefsToUnitySubmeshes(
        List<string> propsRefs,
        Material[] unityMaterials,
        int unitySubmeshCount,
        string meshRef)
    {
        string[] ueNames = BuildUe2SlotNamesFromPropsRefs(propsRefs);
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ueNames,
            unityMaterials,
            unitySubmeshCount,
            meshRef);
        var perSubmesh = new List<string>(unitySubmeshCount);
        for (int u = 0; u < unitySubmeshCount; u++)
            perSubmesh.Add(propsRefs[map[u]]);
        return perSubmesh;
    }

    public static List<string> NormalizeMaterialRefsForMesh(List<string> refs)
    {
        if (refs == null || refs.Count == 0)
            return refs;
        int nonNull = 0;
        string lone = null;
        for (int i = 0; i < refs.Count; i++)
        {
            if (string.IsNullOrEmpty(refs[i]))
                continue;
            nonNull++;
            lone = refs[i];
        }

        if (nonNull == 1 && refs.Count > 1)
            return new List<string> { lone };
        return refs;
    }

    static Material[] MaterialsForSubmeshAlignment(
        Material[] rendererMats,
        string meshFbxPath,
        int submeshCount,
        string meshRef)
    {
        if (!NeedsImportMaterialsForAlignment(rendererMats, submeshCount))
            return rendererMats;
        return LoadFbxImportMaterials(meshFbxPath, submeshCount, meshRef);
    }

    static bool NeedsImportMaterialsForAlignment(Material[] rendererMats, int submeshCount)
    {
        if (rendererMats == null || rendererMats.Length != submeshCount)
            return true;
        for (int i = 0; i < submeshCount; i++)
        {
            if (L2StaticMeshCommittedMatBinding.ShouldReplaceSlotMaterial(rendererMats[i]))
                return true;
        }
        return false;
    }

    static bool TryLoadUe2NoneSlotImporterFork(string meshPackageFolder, int ue2SlotIndex, out Material fork)
    {
        fork = null;
        if (ue2SlotIndex < 0 || string.IsNullOrEmpty(meshPackageFolder))
            return false;
        string path = ("Assets/Resources/Data/StaticMeshes/" + meshPackageFolder + "/Materials/material_"
            + ue2SlotIndex + ".mat").Replace('\\', '/');
        fork = AssetDatabase.LoadAssetAtPath<Material>(path);
        return fork != null;
    }

    static Material[] LoadFbxImportMaterials(string meshFbxPath, int submeshCount, string meshRef)
    {
        if (string.IsNullOrEmpty(meshFbxPath) || submeshCount <= 0)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef
                + ": cannot use FBX import materials for submesh alignment (mesh path "
                + (meshFbxPath ?? "(null)") + ", submeshCount " + submeshCount + ")");
        }

        string path = meshFbxPath.Replace('\\', '/');
        GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (fbxRoot == null)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef
                + ": FBX asset not found at " + path + " (needed for import material names)");
        }

        MeshRenderer mr = null;
        MeshFilter[] meshFilters = fbxRoot.GetComponentsInChildren<MeshFilter>(true);
        for (int f = 0; f < meshFilters.Length; f++)
        {
            MeshFilter mf = meshFilters[f];
            if (mf.sharedMesh == null || mf.sharedMesh.subMeshCount != submeshCount)
                continue;
            mr = mf.GetComponent<MeshRenderer>();
            if (mr != null)
                break;
        }

        if (mr == null)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef
                + ": FBX " + path + " has no MeshRenderer on a MeshFilter with subMeshCount "
                + submeshCount);
        }

        Material[] importMats = mr.sharedMaterials;
        if (importMats == null || importMats.Length == 0)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef
                + ": FBX " + path + " renderer '" + mr.gameObject.name + "' has no import materials");
        }
        if (importMats.Length != submeshCount)
        {
            throw new InvalidDataException("[StaticMesh] " + meshRef
                + ": FBX " + path + " renderer '" + mr.gameObject.name + "' import material count "
                + importMats.Length + " != mesh subMeshCount " + submeshCount);
        }

        for (int i = 0; i < importMats.Length; i++)
        {
            if (importMats[i] == null)
            {
                throw new InvalidDataException("[StaticMesh] " + meshRef
                    + ": FBX " + path + " import material slot " + i + " is null");
            }
        }

        return importMats;
    }

    static Material ResolveMaterial(string uePath, string meshPackageFolder, string meshRef, int slot)
    {
        string shortName = L2Ue2MaterialChain.ShortName(uePath);
        if (string.IsNullOrEmpty(shortName))
            throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + slot + ": empty material path");

        string texPkg = L2StaticMeshMaterialRole.TexturePackageForMeshPackage(meshPackageFolder);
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

        string bareContext = meshRef + " slot " + slot;
        string fromUtilsBare = TextureUtils.GetMaterialPath(uePath);
        if (!string.IsNullOrEmpty(fromUtilsBare))
        {
            Material bare = L2BareTextureMaterialBake.TryCreateOrLoad(uePath, fromUtilsBare, bareContext);
            if (bare != null)
                return bare;
        }

        string wantName = shortName + ".mat";
        if (!string.IsNullOrEmpty(meshPackageFolder))
        {
            string meshMatRoot = "Assets/Resources/Data/StaticMeshes/" + meshPackageFolder;
            if (AssetDatabase.IsValidFolder(meshMatRoot))
            {
            foreach (string guid in AssetDatabase.FindAssets(shortName + " t:Material", new[] { meshMatRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.EndsWith("/Materials/" + wantName, StringComparison.OrdinalIgnoreCase))
                    continue;
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null)
                    return m;
            }
            }
        }

        if (uePath.IndexOf('.') < 0)
        {
            foreach (string guid in AssetDatabase.FindAssets(shortName + " t:Material", new[] { "Assets/Resources/Data/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.EndsWith("/Materials/" + wantName, StringComparison.OrdinalIgnoreCase))
                    continue;
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null)
                    return m;
            }
        }

        return null;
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