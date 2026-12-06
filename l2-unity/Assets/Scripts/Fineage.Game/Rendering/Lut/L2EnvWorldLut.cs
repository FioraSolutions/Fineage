using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// TimeEnv0.INT hourly keys, or live TimeSweep CSV from GetTerrainAmbientColor.
/// Actor ambient stays in L2DayNightLut. This is lighting on geometry, not Yebis.
/// </summary>
public static partial class L2EnvWorldLut
{
    public struct Sample
    {
        public Color terrainAmbient;
        public Color staticMeshAmbient;
        public Color bspAmbient;
        public Color hsvTerrainLight;
        public Color hsvStaticMeshLight;
    }

    const string SweepLutFileName = "L2WorldAmbientLUT.csv";
    const string IntensityLutFileName = "L2TerrainIntensityLUT.csv";
    const string MetaFileName = "TimeEnv0.int";
    const float DefaultTerrainIntensity01 = 156f / 255f;

    static readonly int TerrainAmbientId = Shader.PropertyToID("_L2TerrainAmbient");
    static readonly int StaticMeshAmbientId = Shader.PropertyToID("_L2StaticMeshAmbient");
    static readonly int BspAmbientId = Shader.PropertyToID("_L2BspAmbient");
    static readonly int ActorAmbientId = Shader.PropertyToID("_L2ActorAmbient");
    static readonly int HsvTerrainLightId = Shader.PropertyToID("_L2HsvTerrainLight");
    static readonly int HsvStaticMeshLightId = Shader.PropertyToID("_L2HsvStaticMeshLight");
    static readonly int FogColorId = Shader.PropertyToID("_L2FogColor");
    static readonly int FogEndId = Shader.PropertyToID("_L2FogEnd");
    static readonly int FogScaleId = Shader.PropertyToID("_L2FogScale");
    static readonly int FogEnableId = Shader.PropertyToID("_L2FogEnable");
    static readonly int TerrainColor0ScaleId = Shader.PropertyToID("_L2TerrainColor0Scale");
    static readonly int TerrainIntensityId = Shader.PropertyToID("_L2TerrainIntensity");
    static readonly int TerrainIntensityMapId = Shader.PropertyToID("_L2TerrainIntensityMap");
    static readonly int TerrainIntensityOriginId = Shader.PropertyToID("_L2TerrainIntensityOrigin");
    static readonly int TerrainIntensitySizeId = Shader.PropertyToID("_L2TerrainIntensitySize");
    static readonly int TerrainIntensityValidId = Shader.PropertyToID("_L2TerrainIntensityValid");
    static readonly int TerrainLightDebugId = Shader.PropertyToID("_L2TerrainLightDebug");

    const bool ShowTerrainLightDebug = false;

    static readonly int StaticMeshMaskSlot0Id = Shader.PropertyToID("_L2StaticMeshMaskSlot0");
    static readonly int StaticMeshMaskSlot1Id = Shader.PropertyToID("_L2StaticMeshMaskSlot1");
    static readonly int StaticMeshMaskBlendId = Shader.PropertyToID("_L2StaticMeshMaskBlend");
    static readonly int StaticMeshLightDirectionId = Shader.PropertyToID("_L2StaticMeshLightDirection");

    public const float FogEndUu = 12288f;
    public const float FogRangeUu = 8192f;

    static readonly List<KeyColor> TerrainAmbient = new List<KeyColor>(32);
    static readonly List<KeyColor> StaticMeshAmbient = new List<KeyColor>(32);
    static readonly List<KeyColor> BspAmbient = new List<KeyColor>(32);
    static readonly List<KeyHsv> HsvTerrainLight = new List<KeyHsv>(32);

    static readonly Regex ColorRe = new Regex(
        @"T\s*=\s*([0-9.]+)\s*,\s*R\s*=\s*([0-9.]+)\s*,\s*G\s*=\s*([0-9.]+)\s*,\s*B\s*=\s*([0-9.]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static readonly Regex HsvRe = new Regex(
        @"T\s*=\s*([0-9.]+)\s*,\s*Hue\s*=\s*([0-9.]+)\s*,\s*Sat\s*=\s*([0-9.]+)\s*,\s*Bri\s*=\s*([0-9.]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static readonly List<SweepKey> SweepKeys = new List<SweepKey>(320);
    static readonly List<KeyFloat> TerrainIntensity = new List<KeyFloat>(320);

    static bool _triedLoad;

    public static bool IsReady =>
        SweepKeys.Count >= 2 || (TerrainAmbient.Count >= 2 && StaticMeshAmbient.Count >= 2);

    static float Parse(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    struct SweepKey
    {
        public float tHours;
        public Color terrain;
        public Color staticMesh;
        public Color bsp;
        public Color hsvTerrain;
        public Color hsvStatic;
    }

    struct KeyFloat
    {
        public float tHours;
        public float value;
    }

    struct KeyColor
    {
        public float tHours;
        public Color color;
    }

    struct KeyHsv
    {
        public float tHours;
        public float hue;
        public float sat;
        public float bri;
    }

    static Texture2D _intensityTex;

    /// <summary>
    /// Tiles whose grids are currently part of the sun atlas. The streamer owns this set and
    /// pushes it on every load/unload, so the atlas follows what is actually on screen.
    /// </summary>
    static readonly List<string> _intensityTiles = new List<string>(4);

    static readonly Dictionary<string, L2TerrainIntensityMap> _intensityMaps =
        new Dictionary<string, L2TerrainIntensityMap>(StringComparer.Ordinal);

    static float _atlasOriginX = float.NaN;
    static float _atlasOriginY = float.NaN;
    static int _atlasSliceA = -2;
    static int _atlasSliceB = -2;
    static float _atlasBlend = float.NaN;
    static int _atlasTileSignature;
    static bool _atlasCleared;

    /// <summary>
    /// Registers the tiles the streamer has loaded. A tile without a baked grid logs why and
    /// stays out of the atlas; the shader then reports "no coverage" there instead of a shade.
    /// </summary>
    public static void SetIntensityTiles(IReadOnlyCollection<string> tiles)
    {
        _intensityTiles.Clear();
        if (tiles != null)
        {
            foreach (string tile in tiles)
            {
                if (!string.IsNullOrEmpty(tile))
                    _intensityTiles.Add(tile);
            }
        }

        _intensityTiles.Sort(StringComparer.Ordinal);
        _atlasCleared = false;
        _atlasTileSignature = 0;
        _atlasSliceA = -2;
        _atlasSliceB = -2;
    }

    static L2TerrainIntensityMap LoadIntensityTile(string tile)
    {
        if (_intensityMaps.TryGetValue(tile, out L2TerrainIntensityMap cached))
            return cached;
        L2TerrainIntensityMap map = L2TerrainIntensityMap.Load(tile);
        _intensityMaps[tile] = map;
        return map;
    }
}
