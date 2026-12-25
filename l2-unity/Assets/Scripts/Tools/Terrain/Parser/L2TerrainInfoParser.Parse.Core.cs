#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using System.Globalization;
using System.Text.RegularExpressions;

public partial class L2TerrainInfoParser
{
    public static L2TerrainLayer ParseL2TerrainLayer(string line) {
        return ParseL2TerrainLayer(line, null);
    }

    /// <summary>
    /// Parses one <c>Layers(N)</c> line. <paramref name="mapId"/> is used only to name the tile in a
    /// failure message; a texture that is missing or does not decode stops the bake by tile, slot and
    /// path instead of being replaced with a blank texture.
    /// </summary>
    public static L2TerrainLayer ParseL2TerrainLayer(string line, string mapId) {
        L2TerrainLayer layer = new L2TerrainLayer();
        string tile = string.IsNullOrEmpty(mapId) ? "(unknown tile)" : mapId;

        // The index in Layers(N) is the layer identity, not its position in the parsed list. UE2
        // declares Layers[32] and the indices are sparse (22_22 has 0..9 and 31), so a list that
        // renumbers by insertion order shifts every alphamap channel after the first gap.
        var idx = Regex.Match(line, @"^Layers\((\d+)\)");
        if (idx.Success)
            layer.sourceIndex = int.Parse(idx.Groups[1].Value, CultureInfo.InvariantCulture);

        int equalsIndex = line.IndexOf('=');
        string valueString = line.Substring(equalsIndex + 1, line.Length - equalsIndex - 2);
        string[] valueParts = valueString.Split(',');

        if (valueParts.Length < 4) {
            // Debug.LogError("Invalid layer line: " + line);
            return null;
        }

        string textureInfo = string.Empty;
        string alphaMapInfo = string.Empty;
        string uScaleInfo = string.Empty;
        string vScaleInfo = string.Empty;

        for (int i = 0; i < valueParts.Length; i++) {
            if (valueParts[i].Contains("Texture=")) {
                textureInfo = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("AlphaMap=")) {
                alphaMapInfo = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("UScale=")) {
                uScaleInfo = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("VScale=")) {
                vScaleInfo = valueParts[i].Trim();
            }
        }

        // An empty slot keeps its identity and is still returned. Dropping it here would renumber
        // every later slot in the parsed list; the bake decides what to paint, by slot.
        bool emptyTexture =
            line.IndexOf("Texture=None", StringComparison.OrdinalIgnoreCase) >= 0;

        if (emptyTexture) {
            layer.diffuseTextureRef = "Texture=None";
        } else {
            if (!textureInfo.Contains("Texture")) {
                throw new InvalidOperationException(
                    "Tile " + tile + " layer line " + layer.sourceIndex
                    + " has neither a Texture reference nor Texture=None: " + line);
            }

            layer.diffuseTextureRef = textureInfo;
            layer.texture = TextureUtils.LoadTexture2DStrict(
                textureInfo, L2TerrainGeneratorTool.UV_TEXTURE_SIZE,
                "Tile " + tile + " UV layer " + layer.sourceIndex + " diffuse");
        }

        layer.alphaMapTextureRef = alphaMapInfo;
        bool emptyAlphaMap = string.IsNullOrWhiteSpace(alphaMapInfo)
            || alphaMapInfo.IndexOf("AlphaMap=None", StringComparison.OrdinalIgnoreCase) >= 0;

        // A mask on a slot with no diffuse is half a layer: the bake cannot paint it and must not
        // invent the missing side, so name the tile and slot here rather than in the writer.
        if (!emptyTexture && !emptyAlphaMap) {
            layer.alphaMap = TextureUtils.LoadTexture2DStrict(
                alphaMapInfo, L2TerrainGeneratorTool.UV_LAYER_ALPHAMAP_SIZE,
                "Tile " + tile + " UV layer " + layer.sourceIndex + " AlphaMap");
        }

        // Parse uScale and vScale
        float uScale = L2MetaDataUtils.ParseFloatFromInfo(uScaleInfo);
        float vScale = L2MetaDataUtils.ParseFloatFromInfo(vScaleInfo);

        layer.uScale = uScale;
        layer.vScale = vScale;

        // TerrainMatrix WPlane is the tile matrix origin. Color pan is UPan/VPan.
        var wm = System.Text.RegularExpressions.Regex.Match(line, @"WPlane=\(W=[-0-9.]+,X=([-0-9.]+),Y=([-0-9.]+)");
        if (wm.Success) {
            layer.uOffset = float.Parse(wm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            layer.vOffset = float.Parse(wm.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        var up = System.Text.RegularExpressions.Regex.Match(line, @"UPan=([-0-9.]+)");
        var vp = System.Text.RegularExpressions.Regex.Match(line, @"VPan=([-0-9.]+)");
        if (up.Success) {
            layer.uPan = float.Parse(up.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }
        if (vp.Success) {
            layer.vPan = float.Parse(vp.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        var tr = System.Text.RegularExpressions.Regex.Match(line, @"TextureRotation=([-0-9.]+)");
        if (tr.Success) {
            layer.textureRotation = float.Parse(tr.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        var ax = System.Text.RegularExpressions.Regex.Match(line, @"TextureMapAxis=([A-Za-z0-9_]+)");
        if (ax.Success) {
            string a = ax.Groups[1].Value;
            if (a == "TEXMAPAXIS_XZ" || a == "1") {
                layer.textureMapAxis = 1;
            } else if (a == "TEXMAPAXIS_YZ" || a == "2") {
                layer.textureMapAxis = 2;
            } else {
                layer.textureMapAxis = 0;
            }
        }

        var ua = System.Text.RegularExpressions.Regex.Match(line, @"bUseAlpha=(True|False|true|false|1|0)");
        if (ua.Success) {
            string v = ua.Groups[1].Value;
            layer.useAlpha = v == "True" || v == "true" || v == "1";
        }

        var sc = System.Text.RegularExpressions.Regex.Match(line, @"Scale=\(X=([-0-9.]+),Y=([-0-9.]+),Z=([-0-9.]+)\)");
        if (sc.Success) {
            layer.layerScale = new Vector3(
                float.Parse(sc.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(sc.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(sc.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture));
        }

        return layer;
    }

    public static L2DecoLayer ParseL2DecoLayer(string line) {
        L2DecoLayer layer = new L2DecoLayer();

        string showOnTerrain = string.Empty;
        string densityMap = string.Empty;
        string staticMesh = string.Empty;
        string scaleMultiplier = string.Empty;

        int equalsIndex = line.IndexOf('=');
        string valueString = line.Substring(equalsIndex + 1, line.Length - equalsIndex - 2);
        string[] valueParts = valueString.Split(',');

        for (int i = 0; i < valueParts.Length; i++) {
            if (valueParts[i].Contains("ShowOnTerrain=")) {
                showOnTerrain = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("DensityMap=")) {
                densityMap = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("StaticMesh=")) {
                staticMesh = valueParts[i].Trim();
            }
            if (valueParts[i].Contains("ScaleMultiplier=")) {
                int index = line.IndexOf("ScaleMultiplier=");
                string fromIndex = line.Substring(index);
                int argEndIndex = fromIndex.IndexOf("))");
                scaleMultiplier = fromIndex.Substring(0, argEndIndex + 2);
            }
        }

        layer.hasShowOnTerrain = showOnTerrain.IndexOf("ShowOnTerrain=", StringComparison.Ordinal) >= 0;
        layer.showOnTerrain = layer.hasShowOnTerrain && L2MetaDataUtils.ParseBoolFromInfo(showOnTerrain);
        layer.densityMapRef = densityMap;
        layer.staticMeshRef = staticMesh;
        layer.scaleMapRef = DecoRefOrEmpty(valueParts, "ScaleMap=");
        layer.colorMapRef = DecoRefOrEmpty(valueParts, "ColorMap=");
        layer.densityMapPath = TextureUtils.GetTexturePath(densityMap);
        layer.densityMap = TextureUtils.LoadTexture2DFromInfo(densityMap, L2TerrainGeneratorTool.DECO_LAYER_ALPHAMAP_SIZE);
        layer = UpdateDecoLayerScale(layer, scaleMultiplier);
        layer.staticMesh = StaticMeshUtils.LoadMeshFromInfo(staticMesh);
        layer.hasFade = ParseDecoRange(line, "FadeoutRadius", out float fadeMin, out float fadeMax);
        layer.fadeMinUu = fadeMin;
        layer.fadeMaxUu = fadeMax;
        layer.hasDensity = ParseDecoRange(line, "DensityMultiplier", out float dMin, out float dMax);
        layer.densityMin = dMin;
        layer.densityMax = dMax;
        layer.hasMaxPerQuad = TryParseDecoInt(line, "MaxPerQuad", out int maxPerQuad);
        layer.maxPerQuad = maxPerQuad;
        layer.hasSeed = TryParseDecoInt(line, "Seed", out int seed);
        layer.seed = seed;
        layer.hasAlign = TryParseDecoInt(line, "AlignToTerrain", out int align);
        layer.alignToTerrain = layer.hasAlign && align != 0;
        layer.hasRandomYaw = TryParseDecoInt(line, "RandomYaw", out int randomYaw);
        layer.randomYaw = layer.hasRandomYaw && randomYaw != 0;
        layer.hasShowOnInvisible = TryParseDecoInt(line, "ShowOnInvisibleTerrain", out int invisible);
        layer.showOnInvisibleTerrain = layer.hasShowOnInvisible && invisible != 0;
        if (TryParseDecoInt(line, "LitDirectional", out int lit))
            layer.litDirectional = lit != 0;
        if (TryParseDecoInt(line, "DisregardTerrainLighting", out int disregard))
            layer.disregardTerrainLighting = disregard != 0;
        if (TryParseDecoInt(line, "bForceRender", out int force))
            layer.forceRender = force != 0;
        layer.hasDrawOrder = TryParseDrawOrder(line, out int drawOrder);
        layer.drawOrder = drawOrder;
        if (layer.densityMap == null && !string.IsNullOrEmpty(densityMap) && densityMap.IndexOf("None", StringComparison.Ordinal) < 0)
            Debug.LogError("[Interlude deco] missing density map " + densityMap);
        if (layer.staticMesh == null && !string.IsNullOrEmpty(staticMesh) && staticMesh.IndexOf("None", StringComparison.Ordinal) < 0)
            Debug.LogError("[Interlude deco] missing StaticMesh " + staticMesh);
        return layer;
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
        var m = System.Text.RegularExpressions.Regex.Match(line, @"DrawOrder=([A-Za-z0-9_]+)");
        if (!m.Success)
            return false;
        string name = m.Groups[1].Value;
        if (name == "SORT_NoSort" || name == "0")
            order = 0;
        else if (name == "SORT_BackToFront" || name == "1")
            order = 1;
        else if (name == "SORT_FrontToBack" || name == "2")
            order = 2;
        else if (!int.TryParse(name, out order))
            return false;
        return true;
    }

    static bool ParseDecoRange(string line, string key, out float min, out float max)
    {
        min = 0f;
        max = 0f;
        var m = System.Text.RegularExpressions.Regex.Match(line, key + @"=\(Min=([-0-9.]+),Max=([-0-9.]+)\)");
        if (!m.Success)
            return false;
        return float.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out min)
            && float.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out max);
    }

    /// <summary>
    /// Official TerrainInfo layer 0 is the base and carries the <c>layer0</c> mask. A later layer with
    /// a texture but <c>AlphaMap=none</c> draws nothing (no mask, no weight) and the bake drops it at
    /// the tail; one in the middle is refused there. This validation only names layers that claim a
    /// texture without a mask, so it logs by slot and never drops or repaints anything.
    /// </summary>
    public static void ValidateOfficialUvLayers(string mapId, IList<L2TerrainLayer> layers)
    {
        if (layers == null)
            return;
        string map = string.IsNullOrEmpty(mapId) ? "(unknown map)" : mapId;
        for (int i = 1; i < layers.Count; i++)
        {
            L2TerrainLayer layer = layers[i];
            if (layer == null)
                continue;
            bool hasTexture = layer.texture != null
                || (!string.IsNullOrEmpty(layer.diffuseTextureRef)
                    && layer.diffuseTextureRef.IndexOf("Texture=None", StringComparison.OrdinalIgnoreCase) < 0);
            if (hasTexture && layer.alphaMap == null)
            {
                string texRef = layer.diffuseTextureRef;
                if (!string.IsNullOrEmpty(texRef))
                    texRef = texRef.Trim().TrimStart('(');
                Debug.LogWarning(
                    "[Interlude terrain] " + map + " layer slot " + layer.sourceIndex
                    + " has " + (string.IsNullOrEmpty(texRef) ? "a Texture" : texRef)
                    + " but no AlphaMap; it paints nothing and the bake drops it at the tail.");
            }
        }
    }

    static bool TryParseDecoInt(string line, string key, out int value)
    {
        value = 0;
        var m = System.Text.RegularExpressions.Regex.Match(line, key + @"=([-0-9]+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out value);
    }
}
#endif
