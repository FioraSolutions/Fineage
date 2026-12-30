#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebakes committed <c>_Alphamap.asset</c> tiles for #2817 (mask resize + in-place guid).
/// Unity -batchmode -projectPath l2-unity -executeMethod L2TerrainAlphamap2817Cli.RunRebakeCli
/// Optional: FINEAGE_INTERLUDE_TILES=18_14,l2_lobby (defaults to all 36 enlarged-overlay tiles).
/// Verification report: FINEAGE_2817_VERIFY_REPORT=/path/to/report.md
/// </summary>
public static class L2TerrainAlphamap2817Cli
{
    static readonly string[] DefaultTiles =
    {
        "17_21", "17_22", "17_23", "17_25", "18_14", "18_24", "19_13", "19_14", "19_15",
        "19_18", "19_19", "20_17", "20_18", "20_19", "20_20", "20_22", "20_23", "21_18",
        "21_19", "21_20", "21_21", "21_22", "21_23", "22_21", "22_22", "22_23", "23_11",
        "23_12", "23_13", "23_21", "23_22", "23_23", "24_11", "24_12", "24_13", "l2_lobby",
    };

    public static void DumpBaselineCli()
    {
        string backupRoot = Environment.GetEnvironmentVariable("FINEAGE_2817_BASELINE_ROOT");
        if (string.IsNullOrEmpty(backupRoot))
        {
            Debug.LogError("[2817 baseline] FINEAGE_2817_BASELINE_ROOT required.");
            EditorApplication.Exit(1);
            return;
        }

        Directory.CreateDirectory(backupRoot);
        bool ok = true;
        foreach (string tile in ResolveTiles())
        {
            if (!DumpTileBaseline(tile.Trim(), backupRoot))
                ok = false;
        }

        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool DumpTileBaseline(string tile, string backupRoot)
    {
        string path = $"Assets/Resources/Data/Maps/{tile}/{tile}_Alphamap.asset";
        var arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        if (arr == null)
        {
            Debug.LogError("[2817 baseline] " + tile + ": missing alphamap at " + path);
            return false;
        }
        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0(tile);
        if (info == null)
        {
            Debug.LogError("[2817 baseline] " + tile + ": no TerrainInfo0 metadata.");
            return false;
        }
        string dir = Path.Combine(backupRoot, tile);
        Directory.CreateDirectory(dir);
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(tile, info.uvLayers);
        int slice = 0;
        for (int i = 1; i < slots.Length; i++)
        {
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(tile, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap)
                continue;
            if (slots[i].alphaMap == null)
                continue;
            if (slice >= arr.depth)
                break;
            string hex = Sha256Hex(PackSlice(arr, slice));
            File.WriteAllText(Path.Combine(dir, $"slice{slice}.sha256"), hex);
            slice++;
        }

        return true;
    }

    public static void RunRebakeCli()
    {
        string[] tiles = ResolveTiles();
        bool ok = tiles.Length > 0;
        foreach (string tile in tiles)
        {
            if (!TerrainConverter.RebakeAlphamapForMap(tile.Trim()))
                ok = false;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static void RunVerifyCli()
    {
        string reportPath = Environment.GetEnvironmentVariable("FINEAGE_2817_VERIFY_REPORT")
            ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".work", "fineage-2817-alphamap-verify.md"));
        string backupRoot = Environment.GetEnvironmentVariable("FINEAGE_2817_BASELINE_ROOT");
        if (string.IsNullOrEmpty(backupRoot))
        {
            Debug.LogError("[2817 verify] FINEAGE_2817_BASELINE_ROOT must point at pre-rebake slice dumps (see scripts/verify-terrain-alphamap-2817.py).");
            EditorApplication.Exit(1);
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("| Tile | Slice | Source | Enlarged | Status |");
        sb.AppendLine("|------|-------|--------|----------|--------|");
        bool ok = true;
        foreach (string tile in ResolveTiles())
        {
            if (!VerifyTile(tile.Trim(), backupRoot, sb))
                ok = false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(reportPath) ?? ".");
        File.WriteAllText(reportPath, sb.ToString());
        Debug.Log("[2817 verify] wrote " + reportPath);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static string[] ResolveTiles()
    {
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        if (!string.IsNullOrWhiteSpace(raw))
            return raw.Split(new[] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return DefaultTiles;
    }

    static bool VerifyTile(string tile, string backupRoot, StringBuilder sb)
    {
        string path = $"Assets/Resources/Data/Maps/{tile}/{tile}_Alphamap.asset";
        var arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        if (arr == null)
        {
            sb.AppendLine($"| {tile} | * | | | **MISSING** |");
            return false;
        }

        L2TerrainInfo info = L2T3DInfoParser.LoadMetadata(tile);
        if (info == null)
        {
            sb.AppendLine($"| {tile} | * | | | **NO META** |");
            return false;
        }

        bool tileOk = true;
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(tile, info.uvLayers);
        int slice = 0;
        for (int i = 1; i < slots.Length; i++)
        {
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(tile, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap)
                continue;
            if (slots[i].alphaMap == null)
                continue;

            int srcW = slots[i].alphaMap.width;
            int srcH = slots[i].alphaMap.height;
            bool enlarged = srcW < arr.width || srcH < arr.height;
            string status;
            if (!enlarged)
            {
                bool identical = SliceMatchesResizeIdentity(slots[i].alphaMap, arr, slice);
                string baselineFile = Path.Combine(backupRoot, tile, $"slice{slice}.sha256");
                bool hasBaseline = File.Exists(baselineFile);
                if (identical)
                {
                    if (!hasBaseline)
                    {
                        status = "FAIL missing baseline";
                        tileOk = false;
                    }
                    else if (SliceMatchesBaseline(tile, slice, backupRoot, arr))
                        status = "OK identical";
                    else
                        status = "OK resize identity";
                }
                else if (SliceMatchesBaseline(tile, slice, backupRoot, arr))
                    status = "OK baseline hash";
                else
                {
                    status = "FAIL unchanged bytes";
                    tileOk = false;
                }
            }
            else
            {
                if (!SliceMatchesEnlargedLaw(slots[i].alphaMap, arr, slice))
                {
                    status = "FAIL enlarged law";
                    tileOk = false;
                }
                else
                    status = "OK enlarged law";
            }

            sb.AppendLine($"| {tile} | {slice} | {srcW}x{srcH} | {(enlarged ? "yes" : "no")} | {status} |");
            slice++;
        }

        return tileOk;
    }

    static bool SliceMatchesResizeIdentity(Texture2D src, Texture2DArray arr, int slice)
    {
        Color32[] expected = L2TerrainMaskResizer.ResizeBilinearCornerAligned(
            src.GetPixels32(0), src.width, src.height, arr.width, arr.height);
        Color32[] dstPx = arr.GetPixels32(slice, 0);
        if (expected.Length != dstPx.Length)
            return false;
        for (int i = 0; i < dstPx.Length; i++)
        {
            if (dstPx[i].r != expected[i].r)
                return false;
        }

        return true;
    }

    static bool SliceMatchesBaseline(string tile, int slice, string backupRoot, Texture2DArray arr)
    {
        string file = Path.Combine(backupRoot, tile, $"slice{slice}.sha256");
        if (!File.Exists(file))
            return false;
        string expected = File.ReadAllText(file).Trim();
        string actual = Sha256Hex(PackSlice(arr, slice));
        return string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);
    }

    static string Sha256Hex(byte[] data)
    {
        using SHA256 sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(data);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (byte b in hash)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    static byte[] PackSlice(Texture2DArray arr, int slice)
    {
        Color32[] px = arr.GetPixels32(slice, 0);
        var buf = new byte[px.Length];
        for (int i = 0; i < px.Length; i++)
            buf[i] = px[i].r;
        return buf;
    }

    static bool SliceMatchesEnlargedLaw(Texture2D src, Texture2DArray baked, int slice)
    {
        Color32[] srcPx = src.GetPixels32(0);
        Color32[] dstPx = baked.GetPixels32(slice, 0);
        int srcW = src.width, srcH = src.height, dstW = baked.width, dstH = baked.height;
        if (dstW % srcW != 0 || dstH % srcH != 0)
            return false;
        int kx = dstW / srcW;
        int ky = dstH / srcH;
        Color32[] expected = L2TerrainMaskResizer.ResizeBilinearCornerAligned(srcPx, srcW, srcH, dstW, dstH);
        if (expected.Length != dstPx.Length)
            return false;
        for (int i = 0; i < dstPx.Length; i++)
        {
            if (dstPx[i].r != expected[i].r)
                return false;
        }

        return true;
    }

}
#endif