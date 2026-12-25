using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Maps Interlude SkeletalMesh stems (e.g. ti_mi_tran_m00, goblin_m00, hunter_gargoyle_m00)
/// to their original UE2 MeshAnimation (DefaultAnim) names (e.g. ti_mi_riran_anim, Goblin_animation,
/// hunter_gargolye_anim).
/// Generated automatically by tools/interlude-extract/ExportSkeletalMeshAnimations.java.
/// </summary>
public static class InterludeSkeletalMeshAnimationTable
{
    const string RelativePath = "Data/Meta/InterludeSkeletalMeshAnimation.tsv";

    static readonly Dictionary<string, string> ByMeshStem =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    static bool _loaded;

    public static string CatalogPath =>
        Path.Combine(Application.streamingAssetsPath, RelativePath);

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return ByMeshStem.Count;
        }
    }

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        ByMeshStem.Clear();

        string path = CatalogPath;
        if (!File.Exists(path))
            return;

        using var reader = new StreamReader(path);
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 2)
                continue;
            string meshStem = cols[0].Trim();
            string meshAnim = cols[1].Trim();
            if (meshStem.Length == 0 || meshAnim.Length == 0)
                continue;
            ByMeshStem[meshStem] = meshAnim;
        }
    }

    public static void ReloadForTests()
    {
        _loaded = false;
        EnsureLoaded();
    }

    public static bool TryGetMeshAnimation(string meshStem, out string meshAnimation)
    {
        meshAnimation = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(meshStem))
            return false;
        return ByMeshStem.TryGetValue(meshStem, out meshAnimation);
    }

    public static IEnumerable<KeyValuePair<string, string>> Entries
    {
        get
        {
            EnsureLoaded();
            return ByMeshStem;
        }
    }
}
