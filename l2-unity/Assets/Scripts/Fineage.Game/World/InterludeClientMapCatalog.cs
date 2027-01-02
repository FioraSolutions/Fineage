using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Map tile ids that exist in the official Interlude client (<c>maps/XX_YY.unr</c>).
/// Source: <see cref="RelativePath"/> (generated from <c>Docs/INTERLUDE_TILE_MANIFEST.json</c>).
/// </summary>
public static class InterludeClientMapCatalog
{
    public const string RelativePath = "Data/Map/interlude-client-map-tiles.json";

    static bool _loaded;
    static HashSet<string> _tiles = new HashSet<string>();

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _tiles = new HashSet<string>();

        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
        {
            Debug.LogError(
                "[MapTile] Interlude client map catalog missing at StreamingAssets/"
                + RelativePath
                + "; run scripts/check-inclient-tile-streaming-gap.py --write-client-catalog.");
            return;
        }

        try
        {
            string json = File.ReadAllText(path);
            var root = JsonUtility.FromJson<RootDto>(json);
            if (root?.tiles == null || root.tiles.Length == 0)
            {
                Debug.LogError(
                    "[MapTile] Interlude client map catalog empty at StreamingAssets/" + RelativePath);
                return;
            }

            for (int i = 0; i < root.tiles.Length; i++)
            {
                string id = root.tiles[i];
                if (!string.IsNullOrEmpty(id))
                    _tiles.Add(id);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "[MapTile] Interlude client map catalog parse failed "
                + RelativePath
                + ": "
                + ex.Message);
        }
    }

    public static bool Contains(string tileId)
    {
        if (string.IsNullOrEmpty(tileId))
            return false;
        EnsureLoaded();
        return _tiles.Contains(tileId);
    }

    [Serializable]
    sealed class RootDto
    {
        public string schemaVersion;
        public string[] tiles;
    }
}