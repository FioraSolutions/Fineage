using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>
/// Official map static Light actors extracted from lossless Interlude .unr dumps
/// (Location, LightBrightness, LightHue, LightSaturation, LightRadius, LightType, LightEffect).
/// </summary>
public sealed class OfficialWorldLightTable
{
    public const string RelativePath = "Data/Meta/World/official-world-lights.json.gz";

    static OfficialWorldLightTable _shared;

    public static OfficialWorldLightTable Shared => _shared ??= new OfficialWorldLightTable();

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

        // Inverse-square URP point lights fall below 1% radiance (~2.5/255) past sqrt(I / 0.01).
        // Capping URP culling range to this physical cutoff keeps village lights from stacking
        // 10-15 overlapping 30-60 m spheres that exceed URP per-object Additional Lights limits.
        public const float UrpRangeRadianceCutoff = 0.01f;

        // Exact UE2 ALight::WorldLightRadius() in meters: (LightRadius + 1) * 25 / 52.5.
        public float WorldRangeMeters => L2StaticMeshVertexLight.WorldRadiusUu(radius) * L2StaticMeshVertexLight.UuToMeters;

        // Physically effective URP PointLight range (never larger than UE2 WorldLightRadius).
        public float UnityRange
        {
            get
            {
                float worldRange = WorldRangeMeters;
                float intensity = UnityIntensity;
                if (worldRange <= 0f || intensity <= 0f)
                    return 0f;
                float effectiveRange = Mathf.Sqrt(intensity / UrpRangeRadianceCutoff);
                return Mathf.Min(worldRange, effectiveRange);
            }
        }

        public Color UnityColor => L2StaticMeshVertexLight.LightPlane(hue, saturation, 255f);

        // UE2 LightPlane(hue, saturation, brightness) scales linearly by brightness / 255.
        // UnityColor already carries LightPlane(..., 255), so intensity = brightness / 255 makes
        // UnityColor * UnityIntensity match the exact UE2 FPlane energy (e.g. brightness=64 -> ~0.137,
        // matching captured Interlude D3D9 actor light c227 ~= 0.131).
        public float UnityIntensity => Mathf.Max(brightness, 0f) / 255f;
    }

    readonly Dictionary<string, List<Entry>> _byMap =
        new Dictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);
    readonly List<Entry> _all = new List<Entry>();
    bool _loaded;

    public static IReadOnlyList<Entry> AllEntries => Shared._all;
    public static int Count => Shared._all.Count;
    public static bool HasLights => Count > 0;

    public IReadOnlyList<Entry> Entries => _all;
    public int EntryCount => _all.Count;
    public bool HasAnyLights => EntryCount > 0;

    public static void Load() => Shared.EnsureLoaded();

    public void LoadDefault()
    {
        if (_loaded)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
        LoadFrom(bytes, path);
    }

    public void LoadFrom(byte[] bytes, string pathForErrors)
    {
        _byMap.Clear();
        _all.Clear();
        _loaded = true;
        if (bytes == null || bytes.Length == 0)
        {
            Debug.LogError("OfficialWorldLightTable: missing table path=\"" + pathForErrors + "\"");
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
            Debug.LogError("OfficialWorldLightTable: parse error path=\"" + pathForErrors + "\"");
            return;
        }

        for (int i = 0; i < data.lights.Length; i++)
        {
            Entry entry = data.lights[i];
            if (entry == null)
                continue;
            _all.Add(entry);
            string map = entry.map ?? "";
            if (!_byMap.TryGetValue(map, out List<Entry> list))
            {
                list = new List<Entry>();
                _byMap[map] = list;
            }
            list.Add(entry);
        }
    }

    public static IReadOnlyList<Entry> ForMap(string map)
    {
        Shared.EnsureLoaded();
        return Shared.ForMapInstance(map);
    }

    public IReadOnlyList<Entry> ForMapInstance(string map)
    {
        if (string.IsNullOrEmpty(map))
            return Array.Empty<Entry>();
        return _byMap.TryGetValue(map, out List<Entry> list) ? list : Array.Empty<Entry>();
    }

    public static void CollectNearby(int tileX, int tileY, string sceneName, List<Entry> dest)
    {
        Shared.EnsureLoaded();
        Shared.CollectNearbyInstance(tileX, tileY, sceneName, dest);
    }

    public void CollectNearbyInstance(int tileX, int tileY, string sceneName, List<Entry> dest)
    {
        if (dest == null)
            return;
        dest.Clear();
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            string map = VectorUtils.FormatSwMapName(tileX + dx, tileY + dy);
            if (_byMap.TryGetValue(map, out List<Entry> list))
                dest.AddRange(list);
        }

        if (!string.IsNullOrEmpty(sceneName) && _byMap.TryGetValue(sceneName, out List<Entry> env))
            dest.AddRange(env);
    }

    void EnsureLoaded()
    {
        if (!_loaded)
            LoadDefault();
    }

    static bool IsGzip(byte[] bytes) =>
        bytes != null && bytes.Length >= 2 && bytes[0] == 0x1f && bytes[1] == 0x8b;

}