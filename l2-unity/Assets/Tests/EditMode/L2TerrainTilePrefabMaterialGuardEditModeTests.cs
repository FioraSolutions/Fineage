using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Rebaking terrain via <see cref="TerrainConverter"/> must bind the persisted <c>XX_YY_Mat.mat</c>
/// on the shipped <c>XX_YY.prefab</c>. Assigning <c>Renderer.material</c> leaves {fileID: 0} (magenta ground).
/// </summary>
public sealed class L2TerrainTilePrefabMaterialGuardEditModeTests
{
    static readonly Regex MaterialSlot = new Regex(
        @"m_Materials:\s*\n\s*-\s*\{fileID:\s*(\d+)(?:,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*\d+)?\}",
        RegexOptions.Multiline);

    [Test]
    public void Every_shipped_tile_terrain_prefab_binds_its_mat_asset()
    {
        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        int checkedTiles = 0;

        foreach (string tileDir in Directory.GetDirectories(mapsRoot))
        {
            string tileId = Path.GetFileName(tileDir);
            if (!MapTileLoadPolicy.IsMapTileName(tileId))
                continue;

            string prefabPath = Path.Combine(tileDir, tileId + ".prefab");
            if (!File.Exists(prefabPath))
                continue;

            if (IsRetailMissingTerrainHeightTile(tileId))
                continue;

            checkedTiles++;
            string text = File.ReadAllText(prefabPath);
            var match = MaterialSlot.Match(text);
            if (!match.Success)
            {
                failures.Add(tileId + ": no m_Materials slot in " + prefabPath);
                continue;
            }

            string fileId = match.Groups[1].Value;
            string guid = match.Groups[2].Success ? match.Groups[2].Value : string.Empty;
            if (fileId == "0" || string.IsNullOrEmpty(guid))
            {
                failures.Add(tileId + ": terrain MeshRenderer material is null at Assets/Resources/Data/Maps/"
                    + tileId + "/" + tileId + ".prefab");
                continue;
            }

            string matAsset = "Assets/Resources/Data/Maps/" + tileId + "/" + tileId + "_Mat.mat";
            string matGuid = GuidFromMeta(Path.Combine(tileDir, tileId + "_Mat.mat.meta"));
            if (matGuid == null)
            {
                failures.Add(tileId + ": missing terrain material meta at " + matAsset);
                continue;
            }

            if (!string.Equals(guid, matGuid, System.StringComparison.OrdinalIgnoreCase))
            {
                failures.Add(tileId + ": prefab material guid " + guid + " != " + matAsset + " guid " + matGuid);
            }
        }

        Assert.Greater(checkedTiles, 40, "expected catalog tiles with terrain prefabs");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    static string GuidFromMeta(string metaPath)
    {
        if (!File.Exists(metaPath))
            return null;
        foreach (string line in File.ReadAllLines(metaPath))
        {
            if (line.StartsWith("guid:", System.StringComparison.Ordinal))
                return line.Substring("guid:".Length).Trim();
        }
        return null;
    }

    static bool IsRetailMissingTerrainHeightTile(string tileId) =>
        File.Exists(Path.Combine(
            Application.dataPath,
            "Resources/Data/Maps",
            tileId,
            "Meta",
            "terrain_height_unavailable.json"));
}