using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

/// <summary>Parses <c>Meta/TerrainInfo0.txt</c> fields needed to bake <c>_Deco.bytes</c> (engine-free).</summary>
public static class L2DecoTerrainInfo0Reader
{
    public const int QuadVisibilityWordCount = 2048;
    public const int QuadVisibilityBitmapSide = 256;

    public sealed class TerrainMeta
    {
        public string MapName;
        public float OriginX;
        public float OriginY;
        public float OriginZ;
        public float ScaleX;
        public float ScaleY;
        public float ScaleZ;
        public int GeneratedSectorCounter;
        public int[] QuadVisibilityWords;
        public List<DecoLayerMeta> DecoLayers = new();
    }

    public sealed class DecoLayerMeta
    {
        public bool ShowOnTerrain;
        public bool HasShowOnTerrain;
        public string DensityMapRef = string.Empty;
        public string ScaleMapRef = string.Empty;
        public string ColorMapRef = string.Empty;
        public string StaticMeshRef = string.Empty;
        public bool HasScale;
        public float ScaleXMin;
        public float ScaleXMax;
        public float ScaleYMin;
        public float ScaleYMax;
        public float ScaleZMin;
        public float ScaleZMax;
        public bool HasFade;
        public float FadeMinUu;
        public float FadeMaxUu;
        public bool HasDensity;
        public float DensityMin;
        public float DensityMax;
        public bool HasMaxPerQuad;
        public int MaxPerQuad;
        public bool HasSeed;
        public int Seed;
        public bool HasAlign;
        public bool AlignToTerrain;
        public bool HasRandomYaw;
        public bool RandomYaw;
        public bool HasShowOnInvisible;
        public bool ShowOnInvisibleTerrain;
        public bool LitDirectional;
        public bool DisregardTerrainLighting;
        public bool ForceRender;
        public bool HasDrawOrder;
        public int DrawOrder;
    }

    public static TerrainMeta Load(string mapName, string terrainInfo0Path)
    {
        if (string.IsNullOrEmpty(terrainInfo0Path) || !File.Exists(terrainInfo0Path))
            throw new FileNotFoundException("[Interlude deco] TerrainInfo0.txt missing for " + mapName, terrainInfo0Path);

        bool allowMissingQuadVisibility = TryReadRetailMissingHeightMarkerPath(mapName, out _);
        return LoadFromText(
            mapName,
            File.ReadAllText(terrainInfo0Path),
            terrainInfo0Path,
            allowMissingQuadVisibility);
    }

    /// <summary>Parse committed <c>TerrainInfo0.txt</c> text (Resources or editor file).</summary>
    public static TerrainMeta LoadFromText(
        string mapName,
        string text,
        string sourceLabel = "TerrainInfo0.txt",
        bool allowMissingQuadVisibility = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            throw new InvalidDataException(
                "[Interlude terrain] " + mapName + ": empty TerrainInfo0 at " + sourceLabel);
        }

        var meta = new TerrainMeta { MapName = mapName };
        var quadWords = new Dictionary<int, int>();

        foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.StartsWith("GeneratedSectorCounter=", StringComparison.Ordinal))
            {
                string valueText = line.Substring(line.IndexOf('=') + 1).Trim();
                if (!int.TryParse(valueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int counter) || counter <= 0)
                {
                    throw new InvalidDataException(
                        "[Interlude terrain] " + mapName + ": invalid GeneratedSectorCounter in " + sourceLabel);
                }

                meta.GeneratedSectorCounter = counter;
            }
            else if (line.StartsWith("TerrainScale=", StringComparison.Ordinal))
            {
                ParseVector3(line, out meta.ScaleX, out meta.ScaleY, out meta.ScaleZ);
            }
            else if (line.StartsWith("Location=", StringComparison.Ordinal))
            {
                ParseVector3(line, out meta.OriginX, out meta.OriginY, out meta.OriginZ);
            }
            else if (TryParseQuadVisibilityLine(line, out int qi, out int qw))
            {
                quadWords[qi] = qw;
            }
            else if (line.StartsWith("DecoLayers", StringComparison.Ordinal))
            {
                DecoLayerMeta layer = ParseDecoLayer(line);
                if (layer != null)
                    meta.DecoLayers.Add(layer);
            }
        }

        if (meta.GeneratedSectorCounter <= 0)
        {
            throw new InvalidDataException(
                "[Interlude terrain] " + mapName + ": TerrainInfo0.txt has no GeneratedSectorCounter (" + sourceLabel + ").");
        }

        if (quadWords == null || quadWords.Count == 0)
        {
            if (allowMissingQuadVisibility)
                meta.QuadVisibilityWords = null;
            else
                meta.QuadVisibilityWords = FinalizeQuadVisibility(sourceLabel, quadWords);
        }
        else
        {
            meta.QuadVisibilityWords = FinalizeQuadVisibility(sourceLabel, quadWords);
        }

        return meta;
    }

    /// <summary>
    /// Retail catalog tiles in <c>retail-missing-terrain-height-utx.tsv</c> have TerrainInfo but no height .utx;
    /// Phase A writes a minimal TerrainInfo0 without QuadVisibilityBitmap.
    /// </summary>
    public static bool TryReadRetailMissingHeightMarkerPath(string mapName, out string absolutePath)
    {
        absolutePath = null;
        if (string.IsNullOrWhiteSpace(mapName))
            return false;

        string cwd = Directory.GetCurrentDirectory();
        string[] roots = { cwd, Path.Combine(cwd, "l2-unity"), Path.GetFullPath(Path.Combine(cwd, "..")) };
        foreach (string root in roots)
        {
            string candidate = TerrainHeightUnavailableMarkerPath(root, mapName);
            if (File.Exists(candidate))
            {
                absolutePath = candidate;
                return true;
            }
        }

        return false;
    }

    public static string TerrainHeightUnavailableMarkerPath(string unityProjectRoot, string mapName) =>
        Path.Combine(
            unityProjectRoot,
            "Assets",
            "Resources",
            "Data",
            "Maps",
            mapName,
            "Meta",
            "terrain_height_unavailable.json");

    public static string TerrainInfo0Path(string unityProjectRoot, string mapName)
    {
        return Path.Combine(
            unityProjectRoot,
            "Assets",
            "Resources",
            "Data",
            "Maps",
            mapName,
            "Meta",
            "TerrainInfo0.txt");
    }

    static int[] FinalizeQuadVisibility(string sourcePath, Dictionary<int, int> words)
    {
        if (words == null || words.Count == 0)
            throw new InvalidDataException("[Interlude terrain] QuadVisibilityBitmap missing in " + sourcePath);

        if (words.Count != QuadVisibilityWordCount)
        {
            throw new InvalidDataException("[Interlude terrain] QuadVisibilityBitmap in " + sourcePath
                + " has " + words.Count + " words, need " + QuadVisibilityWordCount);
        }

        int[] arr = new int[QuadVisibilityWordCount];
        for (int i = 0; i < QuadVisibilityWordCount; i++)
        {
            if (!words.TryGetValue(i, out arr[i]))
            {
                throw new InvalidDataException("[Interlude terrain] QuadVisibilityBitmap in " + sourcePath
                    + " is missing word " + i);
            }
        }

        return arr;
    }

    public static bool TryParseQuadVisibilityLine(string line, out int index, out int word)
    {
        index = 0;
        word = 0;
        const string prefix = "QuadVisibilityBitmap(";
        if (line == null || !line.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        int close = line.IndexOf(')', prefix.Length);
        int eq = close >= 0 ? line.IndexOf('=', close) : -1;
        if (close < 0 || eq < 0)
            return false;

        return int.TryParse(line.Substring(prefix.Length, close - prefix.Length), out index)
            && int.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out word);
    }

    static void ParseVector3(string line, out float x, out float y, out float z)
    {
        int equalsIndex = line.IndexOf('=');
        string valueString = line.Substring(equalsIndex + 1, line.Length - equalsIndex - 2);
        string[] valueParts = valueString.Split(',');
        x = float.Parse(valueParts[0].Substring(valueParts[0].IndexOf('=') + 1), CultureInfo.InvariantCulture);
        y = float.Parse(valueParts[1].Substring(valueParts[1].IndexOf('=') + 1), CultureInfo.InvariantCulture);
        z = float.Parse(valueParts[2].Substring(valueParts[2].IndexOf('=') + 1), CultureInfo.InvariantCulture);
    }

    static DecoLayerMeta ParseDecoLayer(string line)
    {
        var layer = new DecoLayerMeta();
        int equalsIndex = line.IndexOf('=');
        string valueString = line.Substring(equalsIndex + 1, line.Length - equalsIndex - 2);
        string[] valueParts = valueString.Split(',');

        string showOnTerrain = string.Empty;
        string densityMap = string.Empty;
        string staticMesh = string.Empty;
        string scaleMultiplier = string.Empty;

        for (int i = 0; i < valueParts.Length; i++)
        {
            string part = valueParts[i].Trim();
            if (part.Contains("ShowOnTerrain=", StringComparison.Ordinal))
                showOnTerrain = part;
            if (part.Contains("DensityMap=", StringComparison.Ordinal))
                densityMap = part;
            if (part.Contains("StaticMesh=", StringComparison.Ordinal))
                staticMesh = part;
            if (part.Contains("ScaleMultiplier=", StringComparison.Ordinal))
            {
                int index = line.IndexOf("ScaleMultiplier=", StringComparison.Ordinal);
                string fromIndex = line.Substring(index);
                int argEndIndex = fromIndex.IndexOf("))", StringComparison.Ordinal);
                scaleMultiplier = fromIndex.Substring(0, argEndIndex + 2);
            }
        }

        layer.HasShowOnTerrain = showOnTerrain.IndexOf("ShowOnTerrain=", StringComparison.Ordinal) >= 0;
        layer.ShowOnTerrain = layer.HasShowOnTerrain && ParseBool(showOnTerrain);
        layer.DensityMapRef = densityMap;
        layer.StaticMeshRef = staticMesh;
        layer.ScaleMapRef = DecoRefOrEmpty(valueParts, "ScaleMap=");
        layer.ColorMapRef = DecoRefOrEmpty(valueParts, "ColorMap=");
        ApplyScaleMultiplier(layer, scaleMultiplier);
        layer.HasFade = ParseDecoRange(line, "FadeoutRadius", out layer.FadeMinUu, out layer.FadeMaxUu);
        layer.HasDensity = ParseDecoRange(line, "DensityMultiplier", out layer.DensityMin, out layer.DensityMax);
        layer.HasMaxPerQuad = TryParseDecoInt(line, "MaxPerQuad", out layer.MaxPerQuad);
        layer.HasSeed = TryParseDecoInt(line, "Seed", out layer.Seed);
        layer.HasAlign = TryParseDecoInt(line, "AlignToTerrain", out int align);
        layer.AlignToTerrain = layer.HasAlign && align != 0;
        layer.HasRandomYaw = TryParseDecoInt(line, "RandomYaw", out int randomYaw);
        layer.RandomYaw = layer.HasRandomYaw && randomYaw != 0;
        layer.HasShowOnInvisible = TryParseDecoInt(line, "ShowOnInvisibleTerrain", out int invisible);
        layer.ShowOnInvisibleTerrain = layer.HasShowOnInvisible && invisible != 0;
        if (TryParseDecoInt(line, "LitDirectional", out int lit))
            layer.LitDirectional = lit != 0;
        if (TryParseDecoInt(line, "DisregardTerrainLighting", out int disregard))
            layer.DisregardTerrainLighting = disregard != 0;
        if (TryParseDecoInt(line, "bForceRender", out int force))
            layer.ForceRender = force != 0;
        layer.HasDrawOrder = TryParseDrawOrder(line, out layer.DrawOrder);
        return layer;
    }

    static void ApplyScaleMultiplier(DecoLayerMeta layer, string scaleMultiplier)
    {
        if (string.IsNullOrEmpty(scaleMultiplier))
            return;
        bool x = TryRange(scaleMultiplier, "X", out float xMin, out float xMax);
        bool y = TryRange(scaleMultiplier, "Y", out float yMin, out float yMax);
        bool z = TryRange(scaleMultiplier, "Z", out float zMin, out float zMax);
        if (!x || !y || !z)
            return;
        layer.HasScale = true;
        layer.ScaleXMin = xMin;
        layer.ScaleXMax = xMax;
        layer.ScaleYMin = yMin;
        layer.ScaleYMax = yMax;
        layer.ScaleZMin = zMin;
        layer.ScaleZMax = zMax;
    }

    static bool TryRange(string text, string axis, out float min, out float max)
    {
        min = 0f;
        max = 0f;
        var m = Regex.Match(text, axis + @"=\(Min=([-0-9.]+),Max=([-0-9.]+)\)");
        if (!m.Success)
            return false;
        return float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out min)
            && float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out max);
    }

    static string DecoRefOrEmpty(string[] parts, string key)
    {
        if (parts == null)
            return string.Empty;
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (part.IndexOf(key, StringComparison.Ordinal) < 0)
                continue;
            if (part.IndexOf("None", StringComparison.Ordinal) >= 0)
                return string.Empty;
            return part;
        }

        return string.Empty;
    }

    static bool TryParseDrawOrder(string line, out int order)
    {
        order = 0;
        var m = Regex.Match(line, @"DrawOrder=([A-Za-z0-9_]+)");
        if (!m.Success)
            return false;
        string name = m.Groups[1].Value;
        if (name == "SORT_NoSort" || name == "0")
            order = 0;
        else if (name == "SORT_BackToFront" || name == "1")
            order = 1;
        else if (name == "SORT_FrontToBack" || name == "2")
            order = 2;
        else if (!int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out order))
            return false;
        return true;
    }

    static bool ParseDecoRange(string line, string key, out float min, out float max)
    {
        min = 0f;
        max = 0f;
        var m = Regex.Match(line, key + @"=\(Min=([-0-9.]+),Max=([-0-9.]+)\)");
        if (!m.Success)
            return false;
        return float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out min)
            && float.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out max);
    }

    static bool TryParseDecoInt(string line, string key, out int value)
    {
        value = 0;
        var m = Regex.Match(line, key + @"=([-0-9]+)");
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    static bool ParseBool(string part)
    {
        int eq = part.IndexOf('=');
        if (eq < 0)
            return false;
        string v = part.Substring(eq + 1).Trim();
        return v == "True" || v == "true" || v == "1";
    }
}