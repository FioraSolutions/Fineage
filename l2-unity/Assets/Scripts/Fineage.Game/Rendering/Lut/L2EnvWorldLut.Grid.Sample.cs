using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public static partial class L2EnvWorldLut
{
    /// <summary>
    /// Uploads the sun atlas for the tiles the streamer currently has loaded.
    ///
    /// Every shipped tile carries its own official <c>TerrainInfo.TIntMap</c>, so the grid
    /// origin is a tile property. One clamped texture with a single hard-coded origin made
    /// every other tile sample one border byte and read as a flat shade. The atlas is now a
    /// mosaic over the bounding box of the active tiles: a cell outside every loaded tile is
    /// written as "no coverage" (.g = 0), which the shader turns into "unknown", never a fill.
    /// </summary>
    static void PushIntensityGrid(float hours)
    {
        Shader.SetGlobalFloat(TerrainLightDebugId, ShowTerrainLightDebug ? 1f : 0f);
        RebuildIntensityAtlas(hours);
    }

    static void RebuildIntensityAtlas(float hours)
    {
        List<string> tiles = _intensityTiles;
        if (tiles.Count == 0)
        {
            // Nothing streamed yet: there is genuinely no grid to sample.
            ClearIntensityAtlas();
            return;
        }

        var maps = new List<L2TerrainIntensityMap>(tiles.Count);
        for (int i = 0; i < tiles.Count; i++)
        {
            L2TerrainIntensityMap map = LoadIntensityTile(tiles[i]);
            if (map != null)
                maps.Add(map);
        }

        if (maps.Count == 0)
        {
            ClearIntensityAtlas();
            return;
        }

        int a;
        int b;
        float u;
        maps[0].Slots(hours, out a, out b, out u);
        // Atlas spans the bounding box of the loaded tiles on the tile grid. Cells start at
        // OriginXUu / CellUu, so the mosaic origin is the min over the tiles in the set.
        float cell = L2TerrainIntensityMap.CellUu;
        int grid = L2TerrainIntensityMap.Grid;
        int minCellX = int.MaxValue;
        int minCellY = int.MaxValue;
        int maxCellX = int.MinValue;
        int maxCellY = int.MinValue;
        for (int i = 0; i < maps.Count; i++)
        {
            L2TerrainIntensityMap map = maps[i];
            int cellX = CellIndex(map.OriginXUu, cell);
            int cellY = CellIndex(map.OriginYUu, cell);
            minCellX = Mathf.Min(minCellX, cellX);
            minCellY = Mathf.Min(minCellY, cellY);
            maxCellX = Mathf.Max(maxCellX, cellX + grid - 1);
            maxCellY = Mathf.Max(maxCellY, cellY + grid - 1);
        }

        int width = maxCellX - minCellX + 1;
        int height = maxCellY - minCellY + 1;
        float originX = minCellX * cell;
        float originY = minCellY * cell;
        var origin = new Vector4(originX, originY, cell, 0f);

        bool sameAtlas = _intensityTex != null
            && _intensityTex.width == width
            && _intensityTex.height == height
            && _atlasOriginX == originX
            && _atlasOriginY == originY
            && _atlasSliceA == a
            && _atlasSliceB == b
            && Mathf.Approximately(_atlasBlend, u)
            && _atlasTileSignature == TileSignature(tiles);
        if (sameAtlas)
            return;

        var pixels = new byte[width * height * 4];
        var plane = new byte[L2TerrainIntensityMap.Plane];
        for (int i = 0; i < maps.Count; i++)
        {
            L2TerrainIntensityMap map = maps[i];
            map.Sample(hours, plane);
            int baseX = CellIndex(map.OriginXUu, cell) - minCellX;
            int baseY = CellIndex(map.OriginYUu, cell) - minCellY;
            for (int y = 0; y < grid; y++)
            {
                int row = ((baseY + y) * width + baseX) * 4;
                int source = y * grid;
                for (int x = 0; x < grid; x++)
                {
                    int dst = row + x * 4;
                    pixels[dst] = plane[source + x];
                    pixels[dst + 1] = 255;
                    pixels[dst + 3] = 255;
                }
            }
        }

        UploadIntensityAtlas(pixels, width, height, origin, a, b, u, tiles);
    }

    static void UploadIntensityAtlas(
        byte[] pixels,
        int width,
        int height,
        Vector4 origin,
        int a,
        int b,
        float u,
        List<string> tiles)
    {
        if (_intensityTex == null || _intensityTex.width != width || _intensityTex.height != height)
        {
            if (_intensityTex != null)
                UnityEngine.Object.DestroyImmediate(_intensityTex);
            _intensityTex = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
            {
                name = "L2TerrainIntensityMosaic",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            _intensityTex.hideFlags = HideFlags.HideAndDontSave;
        }

        _intensityTex.SetPixelData(pixels, 0);
        _intensityTex.Apply(false, false);
        Shader.SetGlobalTexture(TerrainIntensityMapId, _intensityTex);
        Shader.SetGlobalVector(TerrainIntensityOriginId, origin);
        Shader.SetGlobalVector(TerrainIntensitySizeId, new Vector4(width, height, 0f, 0f));
        Shader.SetGlobalFloat(TerrainIntensityValidId, 1f);

        _atlasOriginX = origin.x;
        _atlasOriginY = origin.y;
        _atlasSliceA = a;
        _atlasSliceB = b;
        _atlasBlend = u;
        _atlasTileSignature = TileSignature(tiles);
    }

    static void ClearIntensityAtlas()
    {
        if (_atlasCleared)
            return;
        _atlasCleared = true;
        _atlasTileSignature = 0;
        _atlasSliceA = -2;
        _atlasSliceB = -2;
        Shader.SetGlobalFloat(TerrainIntensityValidId, 0f);
    }

    static int CellIndex(float uu, float cell)
    {
        return Mathf.RoundToInt(uu / cell);
    }

    /// <summary>
    /// Stable hash of the active tile set so a load/unload rebuilds the mosaic even when the
    /// hour and slice pair are unchanged.
    /// </summary>
    static int TileSignature(List<string> tiles)
    {
        unchecked
        {
            int hash = 17;
            for (int i = 0; i < tiles.Count; i++)
                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(tiles[i]);
            return hash;
        }
    }
}
