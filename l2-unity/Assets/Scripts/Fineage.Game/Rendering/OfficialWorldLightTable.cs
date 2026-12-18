using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>
/// Official map static Light actors extracted from lossless Interlude .unr dumps
/// (Location, LightBrightness, LightHue, LightSaturation, LightRadius, LightType, LightEffect).
/// </summary>
public static class OfficialWorldLightTable
{
    public const string RelativePath = "Data/Meta/World/official-world-lights.json.gz";

    [Serializable]
    public class FileData
    {
        public int lightCount;
        public int tileCount;
        public Entry[] lights;
    }

    [Serializable]
    public class Entry
    {
        public string map;
        public string name;
        public int tileX;
        public int tileY;
        public Vector3 location;
        public float brightness;
        public int hue;
        public int saturation;
        public float radius;
        public int lightType;
        public int lightEffect;

        public string Id => (map ?? "") + "/" + (name ?? "");

        public Vector3 UnityPosition => L2StaticMeshVertexLight.ToUnityPosition(location);

        public float UnityRange => L2StaticMeshVertexLight.WorldRadiusUu(radius) * L2StaticMeshVertexLight.UuToMeters;

        public Color UnityColor => L2StaticMeshVertexLight.LightPlane(hue, saturation, 255f);

        // Engine.u/Light.uc defaultproperties: LightBrightness=64 corresponds to Unity intensity 1.0.
        public float UnityIntensity => Mathf.Max(brightness, 0f) / 64f;
    }

    public static Func<byte[]> BytesOverride;
    public static Action<string> ErrorLogged;

    static readonly Dictionary<string, List<Entry>> ByMap =
        new Dictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);
    static readonly List<Entry> All = new List<Entry>();
    static bool _loaded;

    public static IReadOnlyList<Entry> AllEntries => All;
    public static int Count => All.Count;
    public static bool HasLights => Count > 0;

    public static void ClearForTests()
    {
        ByMap.Clear();
        All.Clear();
        _loaded = false;
        BytesOverride = null;
        ErrorLogged = null;
    }

    public static void Load()
    {
        if (_loaded)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        byte[] bytes = BytesOverride != null ? BytesOverride() : (File.Exists(path) ? File.ReadAllBytes(path) : null);
        LoadFrom(bytes, path);
    }

    public static void LoadFrom(byte[] bytes, string pathForErrors)
    {
        ByMap.Clear();
        All.Clear();
        _loaded = true;
        if (bytes == null || bytes.Length == 0)
        {
            Log("OfficialWorldLightTable: missing table path=\"" + pathForErrors + "\"");
            return;
        }

        string json;
        using (var raw = new MemoryStream(bytes, writable: false))
        using (Stream stream = IsGzip(bytes) ? (Stream)new GZipStream(raw, CompressionMode.Decompress) : raw)
        using (var reader = new StreamReader(stream))
            json = reader.ReadToEnd();

        FileData data = JsonUtility.FromJson<FileData>(json);
        if (data == null || data.lights == null)
        {
            Log("OfficialWorldLightTable: parse error path=\"" + pathForErrors + "\"");
            return;
        }

        for (int i = 0; i < data.lights.Length; i++)
        {
            Entry entry = data.lights[i];
            if (entry == null)
                continue;
            All.Add(entry);
            string map = entry.map ?? "";
            if (!ByMap.TryGetValue(map, out List<Entry> list))
            {
                list = new List<Entry>();
                ByMap[map] = list;
            }
            list.Add(entry);
        }
    }

    public static IReadOnlyList<Entry> ForMap(string map)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(map))
            return Array.Empty<Entry>();
        return ByMap.TryGetValue(map, out List<Entry> list) ? list : Array.Empty<Entry>();
    }

    public static void CollectNearby(int tileX, int tileY, string sceneName, List<Entry> dest)
    {
        EnsureLoaded();
        if (dest == null)
            return;
        dest.Clear();
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            string map = VectorUtils.FormatSwMapName(tileX + dx, tileY + dy);
            if (ByMap.TryGetValue(map, out List<Entry> list))
                dest.AddRange(list);
        }

        if (!string.IsNullOrEmpty(sceneName) && ByMap.TryGetValue(sceneName, out List<Entry> env))
            dest.AddRange(env);
    }

    static void EnsureLoaded()
    {
        if (!_loaded)
            Load();
    }

    static bool IsGzip(byte[] bytes) =>
        bytes != null && bytes.Length >= 2 && bytes[0] == 0x1f && bytes[1] == 0x8b;

    static void Log(string message)
    {
        if (ErrorLogged != null)
            ErrorLogged(message);
        else
            Debug.LogError(message);
    }
}
