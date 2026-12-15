#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fineage.TerrainBsp;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2274 rebake entry for the dark-elf village tiles: rebuilds Brushes.prefab +
/// Brushes_Mesh.asset (and its bake stamp) through the current L2BspCsgCarver for
/// the tiles named in the dialog / FINEAGE_INTERLUDE_TILES. The 20_18 tile ships a
/// pre-CSG legacy bake (every additive and subtract polygon as solid geometry), so
/// passages stay sealed until this menu runs. One tile at a time from the dialog;
/// the env var path rebakes the comma list. No tile ids in production code: the
/// dialog pre-fills the village tile but accepts any tile with a Meta dump.
/// </summary>
public static class L2InterludeBrushesRebake2274
{
    [MenuItem("Shnok/0.4. [Interlude] Rebuild BSP brushes for tile...")]
    public static void Menu()
    {
        string prefill = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "20_18";
        string tile = EditorUtility.DisplayDialogComplex("Rebuild BSP brushes",
            "Tile id (Meta/<tile>.t3d must exist):", prefill, "Cancel", "") == 0 ? prefill : null;
        if (tile == null)
            return;
        if (!Rebake(tile))
            Debug.LogError("[Rebake2274] failed for tile " + tile);
    }

    /// <summary>Batchmode / test entry: comma list in FINEAGE_INTERLUDE_TILES.</summary>
    public static void RunCli()
    {
        string tiles = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "20_18";
        bool ok = true;
        foreach (string raw in tiles.Split(','))
        {
            string tile = raw.Trim();
            if (tile.Length == 0) continue;
            ok &= Rebake(tile);
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static bool Rebake(string tile)
    {
        if (string.IsNullOrEmpty(tile))
            throw new ArgumentException("tile id is empty", nameof(tile));
        string folder = "Assets/Resources/Data/Maps/" + tile;
        string metaFolder = Path.GetFullPath(folder + "/Meta");
        L2MetaDump dump;
        try
        {
            dump = L2MetaDumpResolver.ResolveFromMetaFolder(metaFolder, tile);
        }
        catch (InvalidDataException error)
        {
            Debug.LogError("[Rebake2274] " + tile + ": " + error.Message);
            return false;
        }
        if (dump.T3dPath == null)
        {
            Debug.LogError("[Rebake2274] " + tile + ": missing dump " + dump.ExpectedT3dPath);
            return false;
        }

        var brushes = L2T3DBrushParser.ParseFile(dump.T3dPath);
        GameObject root = L2BrushBuilder.BuildBrushesFromT3d(dump.T3dPath);
        string prefab = folder + "/Brushes.prefab";
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(prefab) != null)
            AssetDatabase.DeleteAsset(prefab);
        PrefabUtility.SaveAsPrefabAsset(root, prefab);
        UnityEngine.Object.DestroyImmediate(root);

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string reason = L2BspBrushBakeStamp.StaleReason(folder, brushes, projectRoot);
        if (reason != null)
        {
            Debug.LogError("[Rebake2274] " + tile + ": bake still stale after rebuild: " + reason);
            return false;
        }
        Debug.Log("[Rebake2274] " + tile + " rebaked + stamped -> " + prefab);
        return true;
    }

    /// <summary>All tiles whose committed bake is stale (guard mirror, for the console log).</summary>
    public static IEnumerable<string> StaleTiles()
    {
        string mapsRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data", "Maps"));
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        foreach (string meshPath in Directory.EnumerateFiles(mapsRoot, "Brushes_Mesh.asset", SearchOption.AllDirectories))
        {
            string tile = Path.GetFileName(Path.GetDirectoryName(meshPath));
            string t3d = Path.Combine(mapsRoot, tile, "Meta", tile + ".t3d");
            if (!File.Exists(t3d))
            {
                yield return tile + " (no Meta dump at " + t3d + ")";
                continue;
            }
            var brushes = L2T3DBrushParser.ParseFile(t3d);
            string reason = L2BspBrushBakeStamp.StaleReason("Assets/Resources/Data/Maps/" + tile, brushes, projectRoot);
            if (reason != null)
                yield return tile + ": " + reason;
        }
    }
}
#endif
