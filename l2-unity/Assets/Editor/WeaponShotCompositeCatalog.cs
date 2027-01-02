#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Soul/spirit shot composite prefabs referenced from weapon_shot.int plus beast it_* imports.
/// </summary>
public static class WeaponShotCompositeCatalog
{
    const string WeaponShotIntAssetPath = "Assets/StreamingAssets/Data/Meta/weapon_shot.int";
    const string ResourcesRoot = "Assets/Resources/";

    static readonly string[] ExtraResourcePaths =
    {
        "Data/Effects/imported-missing/it_soul_shot_d_ca/it_soul_shot_d_ca_composite",
        "Data/Effects/imported-missing/it_spirit_shot_d_ca/it_spirit_shot_d_ca_composite",
    };

    public static IReadOnlyList<string> AllCompositeAssetPaths()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string resourcePath in EnumerateResourcePaths())
            paths.Add(ResourcePathToAssetPath(resourcePath));

        var list = new List<string>(paths);
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static bool IsWeaponShotCompositeAssetPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return false;

        string normalized = assetPath.Replace('\\', '/');
        foreach (string candidate in AllCompositeAssetPaths())
        {
            if (string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static IEnumerable<string> EnumerateResourcePaths()
    {
        string intPath = Path.Combine(Application.dataPath, "..", WeaponShotIntAssetPath).Replace('\\', '/');
        intPath = Path.GetFullPath(intPath);
        if (File.Exists(intPath))
        {
            foreach (string line in File.ReadAllLines(intPath))
            {
                string trimmed = line.Trim();
                int split = trimmed.IndexOf('=');
                if (split <= 0)
                    continue;
                string key = trimmed.Substring(0, split).Trim();
                if (!key.Equals("Prefab", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("SpiritPrefab", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string value = trimmed.Substring(split + 1).Trim();
                if (value.Length > 0)
                    yield return value;
            }
        }

        for (int i = 0; i < ExtraResourcePaths.Length; i++)
            yield return ExtraResourcePaths[i];
    }

    public static string ResourcePathToAssetPath(string resourcePath) =>
        ResourcesRoot + resourcePath.Replace('\\', '/').TrimEnd('/') + ".prefab";
}
#endif