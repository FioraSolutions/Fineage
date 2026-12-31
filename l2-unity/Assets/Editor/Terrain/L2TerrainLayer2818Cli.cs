#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebakes committed <c>_Layer.asset</c> tiles for #2818 (BC7 overlay diffuse arrays at max source extent).
/// Unity -batchmode -projectPath l2-unity -executeMethod L2TerrainLayer2818Cli.RunRebakeCli
/// Optional: FINEAGE_INTERLUDE_TILES=20_17,l2_lobby
/// </summary>
public static class L2TerrainLayer2818Cli
{
    static readonly string[] DefaultTiles =
    {
        "17_21", "17_22", "19_13", "19_21", "20_17", "21_19", "22_21", "23_20", "23_21", "l2_lobby",
    };

    public static void RunRebakeCli()
    {
        string[] tiles = ResolveTiles();
        bool ok = tiles.Length > 0;
        foreach (string tile in tiles)
        {
            if (!TerrainConverter.RebakeLayerAssetForMap(tile.Trim()))
                ok = false;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    public static void RunVerifyCli()
    {
        var sb = new StringBuilder();
        sb.AppendLine("| Tile | Required | Committed | Status |");
        sb.AppendLine("|------|----------|-----------|--------|");
        bool ok = true;
        foreach (string tile in ResolveTiles())
        {
            if (!VerifyTile(tile.Trim(), sb))
                ok = false;
        }

        string reportPath = Environment.GetEnvironmentVariable("FINEAGE_2818_VERIFY_REPORT")
            ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".work", "fineage-2818-layer-verify.md"));
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath) ?? ".");
        File.WriteAllText(reportPath, sb.ToString());
        Debug.Log("[2818 verify] wrote " + reportPath);
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool VerifyTile(string tile, StringBuilder sb)
    {
        var res = L2ConvertedTerrainValidator.Validate(tile);
        L2TerrainInfo info = L2T3DInfoParser.LoadMetadata(tile);
        L2TerrainLayer[] slots = info != null
            ? L2TerrainSourceSlotRule.PlaceBySourceSlot(tile, info.uvLayers)
            : null;
        if (!L2TerrainOverlayArrayBakePolicy.TryComputeRequiredLayerArraySizeForTile(tile, slots, out int reqW, out int reqH))
        {
            sb.AppendLine($"| {tile} | ? | ? | **EXTENT FAIL** |");
            return false;
        }

        string layerPath = $"Assets/Resources/Data/Maps/{tile}/{tile}_Layer.asset";
        var arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(layerPath);
        if (arr == null)
        {
            sb.AppendLine($"| {tile} | {reqW}x{reqH} | missing | **MISSING** |");
            return false;
        }

        bool sizeOk = arr.width >= reqW && arr.height >= reqH;
        bool fmtOk = arr.format == TextureFormat.BC7;
        string status = sizeOk && fmtOk ? "OK" : (sizeOk ? "FAIL format" : "FAIL size");
        if (res.errors.Exists(e => e.Contains("_Layers is")))
            status = "FAIL validator";
        sb.AppendLine($"| {tile} | {reqW}x{reqH} | {arr.width}x{arr.height} {arr.format} | {status} |");
        return sizeOk && fmtOk && !res.errors.Exists(e => e.Contains("_Layers is"));
    }

    static string[] ResolveTiles()
    {
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        if (!string.IsNullOrWhiteSpace(raw))
            return raw.Split(new[] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return DefaultTiles;
    }
}
#endif