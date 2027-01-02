#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Retail Interlude maps that reference a TerrainMap height package (.utx) the client never shipped.
/// Phase A records these under Meta/terrain_height_unavailable.json; terrain bake steps skip loudly.
/// </summary>
public static class L2TerrainHeightAvailability
{
    public const string MarkerFileName = "terrain_height_unavailable.json";

    public static bool TryReadUnavailable(string tileId, out string terrainMapReference, out string reason)
    {
        terrainMapReference = null;
        reason = null;
        if (string.IsNullOrWhiteSpace(tileId))
            return false;

        string path = Path.Combine(L2InterludeMapPaths.AbsoluteMetaFolder(tileId), MarkerFileName);
        if (!File.Exists(path))
            return false;

        try
        {
            string json = File.ReadAllText(path);
            TerrainHeightUnavailableRecord record = JsonUtility.FromJson<TerrainHeightUnavailableRecord>(json);
            if (record == null || string.IsNullOrWhiteSpace(record.reason))
            {
                reason = "terrain_height_unavailable.json is present but has no reason for tile " + tileId;
                terrainMapReference = record?.terrain_map;
                return true;
            }

            terrainMapReference = record.terrain_map;
            reason = record.reason.Trim();
            return true;
        }
        catch (Exception ex)
        {
            reason = MarkerFileName + " for " + tileId + " could not be read: " + ex.Message;
            return true;
        }
    }

    [Serializable]
    sealed class TerrainHeightUnavailableRecord
    {
        public string tile_id;
        public string terrain_map;
        public string height_utx;
        public string reason;
    }
}
#endif