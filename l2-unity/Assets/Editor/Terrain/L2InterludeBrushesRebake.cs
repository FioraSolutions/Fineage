#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fineage.TerrainBsp;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generic BSP brush rebake for any tile (replaces the #2274 one-off menu):
/// rebuilds Brushes.prefab + Brushes_Mesh.asset (and its bake stamp) through
/// the current L2BspCsgCarver for the tile named in the dialog. No tile ids
/// in production code: the dialog asks for the tile explicitly (no env var,
/// no default), and the batchmode entry takes the tile list from
/// FINEAGE_INTERLUDE_TILES. One tile per dialog run.
/// </summary>
public static class L2InterludeBrushesRebake
{
    [MenuItem("Shnok/0.4. [Interlude] Rebake BSP brushes for tile...")]
    public static void Menu()
    {
        // The tile is chosen by the Meta/<tile>.t3d file itself: no free-text
        // prompt and no default tile id. Cancelling the panel is a no-op.
        string path = EditorUtility.OpenFilePanel("Choose Meta/<tile>.t3d to rebake",
            Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data", "Maps")), "t3d");
        if (string.IsNullOrEmpty(path))
            return;
        string metaDir = Path.GetDirectoryName(path);
        string tileDir = string.IsNullOrEmpty(metaDir) ? null : Path.GetDirectoryName(metaDir);
        if (!string.Equals(Path.GetFileName(path), Path.GetFileName(tileDir) + ".t3d", StringComparison.Ordinal))
        {
            Debug.LogError("[Rebake] pick a tile dump at Maps/<tile>/Meta/<tile>.t3d, got: " + path);
            return;
        }
        string tileId = Path.GetFileNameWithoutExtension(path);
        if (!Rebake(tileId))
            Debug.LogError("[Rebake] failed for tile " + tileId);
    }

    /// <summary>Batchmode / test entry: comma list in FINEAGE_INTERLUDE_TILES (explicit, no default).</summary>
    public static void RunCli()
    {
        string tiles = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        if (string.IsNullOrWhiteSpace(tiles))
        {
            Debug.LogError("[Rebake] FINEAGE_INTERLUDE_TILES is not set; refusing to guess a tile id");
            EditorApplication.Exit(2);
            return;
        }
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
        // No catch / no log-and-return: a missing or ambiguous dump throws
        // InvalidDataException naming the tile and the expected path, and the
        // batchmode job (RunCli / FineagePendingEditorJobs) fails through its
        // common handler instead of reporting a silent false.
        L2MetaDump dump = L2MetaDumpResolver.ResolveFromMetaFolder(metaFolder, tile);
        if (dump.T3dPath == null)
            throw new InvalidDataException("[Rebake] tile '" + tile + "': missing dump, expected at " + dump.ExpectedT3dPath);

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
            Debug.LogError("[Rebake] " + tile + ": bake still stale after rebuild: " + reason);
            return false;
        }
        Debug.Log("[Rebake] " + tile + " rebaked + stamped -> " + prefab);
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
            // One resolver owns "which Meta placement dump does this tile have" (#2064).
            L2MetaDump dump = L2MetaDumpResolver.ResolveFromMetaFolder(
                Path.Combine(mapsRoot, tile, "Meta"), tile);
            if (dump.T3dPath == null)
            {
                yield return tile + " (no Meta dump at " + dump.ExpectedT3dPath + ")";
                continue;
            }
            var brushes = L2T3DBrushParser.ParseFile(dump.T3dPath);
            string reason = L2BspBrushBakeStamp.StaleReason("Assets/Resources/Data/Maps/" + tile, brushes, projectRoot);
            if (reason != null)
                yield return tile + ": " + reason;
        }
    }
}
#endif
