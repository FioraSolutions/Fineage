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
    static List<string> s_texIndexNames;
    static List<string> s_texIndexPackages;
    static bool s_texIndexLoaded;
    static Dictionary<string, List<string>> s_propsIndexPackages;
    static bool s_propsIndexLoaded;

    static readonly Regex MaterialSlotRe = new Regex(
        @"Material\s*=\s*(?:Texture|Shader|FinalBlend|Combiner|Material|TexPanner|TexOscillator|TexRotator|TexScaler)'(?<path>[^']+)'",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static void AssignMissingSlots(GameObject root, string meshFbxPath, string meshRef)
    {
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
                Material mat = ResolveMaterial(ueRef, meshPkg, meshRef, i, propsText);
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

    static Material ResolveMaterial(string uePath, string meshPackageFolder, string meshRef, int slot, string propsText)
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
        if (!string.IsNullOrEmpty(pkg)
            && AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Resources/Data/Textures/" + pkg + "/Materials/" + shortName + ".mat") == null
            && !PackagesFromPropsIndex(shortName).Contains(pkg)
            && !PackagesForShortTexture(shortName).Contains(pkg))
        {
            pkg = null;
        }
        if (!string.IsNullOrEmpty(pkg) && !pkg.Equals(texPkg, StringComparison.OrdinalIgnoreCase))
            candidates = Prepend(candidates, "Assets/Resources/Data/Textures/" + pkg + "/Materials/" + shortName + ".mat");

        if (string.IsNullOrEmpty(pkg))
        {
            List<string> indexed = PackagesForShortTexture(shortName);
            List<string> fromProps = PackagesFromPropsIndex(shortName);
            for (int i = 0; i < fromProps.Count; i++)
            {
                if (!indexed.Contains(fromProps[i]))
                    indexed.Add(fromProps[i]);
            }
            if (indexed.Count == 1)
            {
                candidates = Prepend(candidates,
                    "Assets/Resources/Data/Textures/" + indexed[0] + "/Materials/" + shortName + ".mat");
            }
            else if (indexed.Count > 1)
            {
                string hinted = DisambiguateIndexedPackage(propsText, indexed, meshPackageFolder);
                candidates = Prepend(candidates,
                    "Assets/Resources/Data/Textures/" + hinted + "/Materials/" + shortName + ".mat");
            }
        }

        candidates = AppendIndexedMaterialCandidates(propsText, shortName, pkg, meshPackageFolder, candidates);

        Material loaded = null;
        string loadedPath = null;
        for (int i = 0; i < candidates.Length; i++)
        {
            if (string.IsNullOrEmpty(candidates[i]))
                continue;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(candidates[i]);
            if (m == null)
                continue;
            if (loaded != null && !ReferenceEquals(loaded, m))
            {
                throw new InvalidDataException("[StaticMesh] " + meshRef + " slot " + slot
                    + ": ambiguous material '" + shortName + "' at " + loadedPath + " and " + candidates[i]
                    + " (props Material='" + uePath + "')");
            }
            loaded = m;
            loadedPath = candidates[i];
        }

        return loaded;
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

    static string[] AppendIndexedMaterialCandidates(
        string propsText, string shortName, string qualifiedPkg, string meshPackageFolder, string[] candidates)
    {
        List<string> indexed = PackagesForShortTexture(shortName);
        List<string> fromProps = PackagesFromPropsIndex(shortName);
        for (int i = 0; i < fromProps.Count; i++)
        {
            if (!indexed.Contains(fromProps[i]))
                indexed.Add(fromProps[i]);
        }
        if (indexed.Count == 0)
            return candidates;
        string pick = indexed.Count == 1
            ? indexed[0]
            : DisambiguateIndexedPackage(propsText, indexed, meshPackageFolder);
        if (!string.IsNullOrEmpty(qualifiedPkg)
            && string.Equals(pick, qualifiedPkg, StringComparison.OrdinalIgnoreCase))
            return candidates;
        string path = "Assets/Resources/Data/Textures/" + pick + "/Materials/" + shortName + ".mat";
        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].Equals(path, StringComparison.OrdinalIgnoreCase))
                return candidates;
        }
        var list = new List<string>(candidates) { path };
        return list.ToArray();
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

    static void EnsureTextureIndex()
    {
        if (s_texIndexLoaded)
            return;
        s_texIndexNames = new List<string>();
        s_texIndexPackages = new List<string>();
        var paths = new List<string>();
        string indexPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Materials/ue2-texture-index.tsv");
        if (!File.Exists(indexPath))
        {
            throw new FileNotFoundException("[StaticMesh] UE2 texture index missing at " + indexPath, indexPath);
        }
        L2Ue2MaterialApply.LoadIndex(indexPath, s_texIndexNames, s_texIndexPackages, paths);
        if (s_texIndexNames.Count == 0)
        {
            throw new InvalidDataException("[StaticMesh] UE2 texture index at " + indexPath + " is empty");
        }
        s_texIndexLoaded = true;
    }

    /// <summary>
    /// When the texture index lists the same short name in multiple packages, pick the package
    /// where the most Materials[] entries in this mesh props file resolve to committed .mat assets.
    /// </summary>
    static string DisambiguateIndexedPackage(string propsText, List<string> indexedPackages, string meshPackageFolder)
    {
        if (indexedPackages == null || indexedPackages.Count <= 1)
            return indexedPackages != null && indexedPackages.Count == 1 ? indexedPackages[0] : null;
        var refs = ParseMaterialRefs(propsText);
        string meshTexPkg = TexturePackageForMeshPackage(meshPackageFolder);
        string best = null;
        int bestScore = -1;
        var tied = new List<string>();
        for (int p = 0; p < indexedPackages.Count; p++)
        {
            string candidatePkg = indexedPackages[p];
            int score = 0;
            for (int r = 0; r < refs.Count; r++)
            {
                if (!string.IsNullOrEmpty(L2Ue2MaterialChain.PackageName(refs[r])))
                    continue;
                string sn = L2Ue2MaterialChain.ShortName(refs[r]);
                if (string.IsNullOrEmpty(sn))
                    continue;
                string path = "Assets/Resources/Data/Textures/" + candidatePkg + "/Materials/" + sn + ".mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                    score++;
            }
            if (score > bestScore)
            {
                bestScore = score;
                best = candidatePkg;
                tied.Clear();
                tied.Add(candidatePkg);
            }
            else if (score == bestScore && score >= 0)
            {
                tied.Add(candidatePkg);
            }
        }
        if (bestScore <= 0)
        {
            throw new InvalidDataException("[StaticMesh] no committed .mat in indexed packages for props ("
                + string.Join(", ", indexedPackages) + ")");
        }
        if (tied.Count > 1)
        {
            for (int i = 0; i < tied.Count; i++)
            {
                if (string.Equals(tied[i], meshTexPkg, StringComparison.OrdinalIgnoreCase))
                    return tied[i];
            }
            throw new InvalidDataException("[StaticMesh] ambiguous texture package in props; indexed packages: "
                + string.Join(", ", tied) + " (mesh texture package " + meshTexPkg + ")");
        }
        return best;
    }

    static void EnsurePropsIndex()
    {
        if (s_propsIndexLoaded)
            return;
        s_propsIndexPackages = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string indexPath = Path.Combine(Application.streamingAssetsPath, L2TwoSidedMaterials.PropsIndexRelative);
        if (!File.Exists(indexPath))
        {
            throw new FileNotFoundException("[StaticMesh] UE2 props index missing at " + indexPath, indexPath);
        }
        string[] lines = File.ReadAllLines(indexPath);
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == 0 && lines[i].StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = lines[i].Split('\t');
            if (cells.Length < 2 || cells[0].Length == 0 || cells[1].Length == 0)
                continue;
            string package = cells[0];
            string name = cells[1];
            if (!s_propsIndexPackages.TryGetValue(name, out List<string> list))
                s_propsIndexPackages[name] = list = new List<string>();
            bool dup = false;
            for (int j = 0; j < list.Count; j++)
            {
                if (string.Equals(list[j], package, StringComparison.OrdinalIgnoreCase))
                {
                    dup = true;
                    break;
                }
            }
            if (!dup)
                list.Add(package);
        }
        s_propsIndexLoaded = true;
    }

    static List<string> PackagesFromPropsIndex(string shortName)
    {
        if (string.IsNullOrEmpty(shortName))
            return new List<string>();
        EnsurePropsIndex();
        if (s_propsIndexPackages.TryGetValue(shortName, out List<string> list))
            return new List<string>(list);
        return new List<string>();
    }

    static List<string> PackagesForShortTexture(string shortName)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(shortName))
            return list;
        EnsureTextureIndex();
        int count = Math.Min(s_texIndexNames.Count, s_texIndexPackages.Count);
        for (int i = 0; i < count; i++)
        {
            if (!string.Equals(s_texIndexNames[i], shortName, StringComparison.OrdinalIgnoreCase))
                continue;
            string pkg = s_texIndexPackages[i];
            bool dup = false;
            for (int j = 0; j < list.Count; j++)
            {
                if (string.Equals(list[j], pkg, StringComparison.OrdinalIgnoreCase))
                {
                    dup = true;
                    break;
                }
            }
            if (!dup)
                list.Add(pkg);
        }
        return list;
    }
}
#endif