using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// <c>XX_YY_Deco.bytes</c> must ship every official DecoLayer from TerrainInfo0; #2337 dropped 18_14 layer 3 silently.
/// </summary>
public sealed class L2DecoArchiveLayerCountEditModeTests
{
    static readonly Regex DecoLayerLine = new Regex(@"^\s*DecoLayers\(", RegexOptions.Multiline);

    [Test]
    public void Every_shipped_deco_archive_matches_TerrainInfo0_layer_count()
    {
        string maps = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        int archives = 0;

        foreach (string infoPath in Directory.GetFiles(maps, "TerrainInfo0.txt", SearchOption.AllDirectories))
        {
            string tileId = new DirectoryInfo(Path.GetDirectoryName(infoPath)).Parent.Name;
            if (!MapTileLoadPolicy.IsMapTileName(tileId))
                continue;

            int official = DecoLayerLine.Matches(File.ReadAllText(infoPath)).Count;
            if (official == 0)
                continue;

            string bytesPath = Path.Combine(maps, tileId, tileId + "_Deco.bytes");
            if (!File.Exists(bytesPath))
            {
                failures.Add(tileId + ": TerrainInfo0 declares " + official + " DecoLayers but "
                    + "Assets/Resources/Data/Maps/" + tileId + "/" + tileId + "_Deco.bytes is missing");
                continue;
            }

            archives++;
            byte[] raw = File.ReadAllBytes(bytesPath);
            if (!L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error))
            {
                failures.Add(tileId + ": " + error);
                continue;
            }

            int baked = tile.Layers == null ? 0 : tile.Layers.Length;
            if (baked != official)
            {
                failures.Add(tileId + ": " + tileId + "_Deco.bytes has " + baked + " layer(s) but TerrainInfo0/Meta declares "
                    + official + " at Assets/Resources/Data/Maps/" + tileId + "/Meta/TerrainInfo0.txt");
            }
        }

        Assert.Greater(archives, 10, "expected multiple shipped deco archives");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}