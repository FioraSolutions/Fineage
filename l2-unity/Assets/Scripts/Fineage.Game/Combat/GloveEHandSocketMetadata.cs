using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glove skeletal mesh <c>e_Hand</c> / <c>e_LHand</c> AttachCoords from original Interlude <c>.ukx</c>
/// (see <c>tools/interlude/export_glove_e_hand_sockets.sh</c>).
/// </summary>
public static class GloveEHandSocketMetadata
{
    public const string ResourcesPath = "Data/Animations/glove_e_hand_sockets";
    public const int ExpectedSchemaVersion = 1;

    /// <summary>Unreal units → metres (same scale as part rig / PSK import).</summary>
    public const float UeUnitToMetres = 0.019f;

    [Serializable]
    public sealed class AttachCoords
    {
        public string alias;
        public string bone;
        public float[] origin;
        public float[] axisX;
        public float[] axisY;
        public float[] axisZ;
    }

    [Serializable]
    public sealed class Entry
    {
        public string mesh;
        public string ukxPackage;
        public AttachCoords right;
        public AttachCoords left;
    }

    [Serializable]
    sealed class Payload
    {
        public int schemaVersion;
        public Entry[] sockets;
    }

    static Dictionary<string, Entry> _byMesh;
    static Dictionary<string, Entry> _override;

    public static void SetTestOverride(Dictionary<string, Entry> entries)
    {
        if (entries == null)
        {
            _override = null;
            return;
        }
        var copy = new Dictionary<string, Entry>(entries.Count, StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, Entry> kv in entries)
            copy[kv.Key] = kv.Value;
        _override = copy;
    }

    public static void ClearTestOverride() => _override = null;

    public static void ResetCache() => _byMesh = null;

    public static Dictionary<string, Entry> ParseJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("[GloveEHandSocketMetadata] metadata JSON is empty");

        Payload payload = JsonUtility.FromJson<Payload>(json);
        if (payload == null)
            throw new InvalidOperationException("[GloveEHandSocketMetadata] failed to deserialize metadata JSON");
        if (payload.schemaVersion != ExpectedSchemaVersion)
        {
            throw new InvalidOperationException(
                "[GloveEHandSocketMetadata] unsupported schemaVersion=" + payload.schemaVersion
                + " (expected " + ExpectedSchemaVersion + ")");
        }
        if (payload.sockets == null || payload.sockets.Length == 0)
            throw new InvalidOperationException("[GloveEHandSocketMetadata] metadata JSON contains no sockets");

        var map = new Dictionary<string, Entry>(payload.sockets.Length, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < payload.sockets.Length; i++)
        {
            Entry entry = payload.sockets[i];
            if (entry == null || string.IsNullOrEmpty(entry.mesh))
                throw new InvalidOperationException("[GloveEHandSocketMetadata] null or empty mesh at index " + i);
            if (map.ContainsKey(entry.mesh))
                throw new InvalidOperationException("[GloveEHandSocketMetadata] duplicate mesh key '" + entry.mesh + "'");
            map[entry.mesh] = entry;
        }
        return map;
    }

    static Dictionary<string, Entry> Table
    {
        get
        {
            if (_override != null)
                return _override;
            if (_byMesh != null)
                return _byMesh;

            TextAsset asset = Resources.Load<TextAsset>(ResourcesPath);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "[GloveEHandSocketMetadata] required resource missing at Resources/" + ResourcesPath
                    + ".json (regenerate with tools/interlude/export_glove_e_hand_sockets.sh)");
            }
            _byMesh = ParseJson(asset.text);
            return _byMesh;
        }
    }

    public static string CanonicalMeshKey(string rendererOrAssetName)
    {
        if (string.IsNullOrEmpty(rendererOrAssetName))
            return string.Empty;
        string s = rendererOrAssetName.Trim();
        if (s.EndsWith("(Clone)", StringComparison.Ordinal))
            s = s.Substring(0, s.Length - "(Clone)".Length).Trim();
        int dot = s.LastIndexOf('.');
        if (dot >= 0)
            s = s.Substring(dot + 1);
        return s;
    }

    public static bool TryGet(string meshKey, out Entry entry)
    {
        entry = null;
        meshKey = CanonicalMeshKey(meshKey);
        if (string.IsNullOrEmpty(meshKey))
            return false;
        return Table.TryGetValue(meshKey, out entry);
    }
}