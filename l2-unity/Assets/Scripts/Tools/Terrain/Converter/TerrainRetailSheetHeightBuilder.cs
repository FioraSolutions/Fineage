#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Builds per-vertex Unity local Y for the retail 257×257 sheet from heightmaps and neighbours.
/// Interior vertices use this tile's heightmap texels. Row/col 256 copy neighbour texel row/col 0
/// (retail shared border). Missing neighbours repeat the own edge texel 255.
/// </summary>
public static class TerrainRetailSheetHeightBuilder
{
    sealed class NeighborCache
    {
        public readonly TerrainHeightmapSamples Samples;
        public readonly Vector3 LocationUu;
        public readonly Vector3 TerrainScaleUu;

        public NeighborCache(L2TerrainInfo info, TerrainHeightmapSamples samples)
        {
            Samples = samples;
            LocationUu = info.location;
            TerrainScaleUu = info.terrainScale;
        }
    }

    public struct BuildReport
    {
        public List<string> RepeatedBorders;
    }

    public static float[] BuildLocalHeights(
        string tileId,
        L2TerrainInfo terrainInfo,
        TerrainRetailVertexGrid grid,
        out BuildReport report)
    {
        report = new BuildReport { RepeatedBorders = new List<string>() };
        if (terrainInfo == null)
            throw new ArgumentNullException(nameof(terrainInfo));

        var own = TerrainHeightmapSamples.ReadBmp(terrainInfo.terrainMapPath, tileId);
        if (own.Width != grid.Heightmap.Width || own.Height != grid.Heightmap.Height)
        {
            throw new InvalidOperationException(
                "[TerrainRetail] " + tileId + ": heightmap is " + own.Width + "x" + own.Height
                + " but expected " + grid.Heightmap.Width + "x" + grid.Heightmap.Height + ".");
        }

        var cache = new Dictionary<string, NeighborCache>(StringComparer.Ordinal);
        cache[tileId] = new NeighborCache(terrainInfo, own);

        float cornerY = L2Ue2Terrain.UnityCorner(
            terrainInfo.location,
            grid.SheetSizeUu(terrainInfo.terrainScale)).y;

        int q = grid.QuadsX;
        var heights = new float[grid.VertexCount];

        bool onWorldTileGrid = L2TerrainTilePosition.TryParse(tileId, out int tx, out int ty);

        for (int vz = 0; vz < grid.VertexHeight; vz++)
        {
            for (int vx = 0; vx < grid.VertexWidth; vx++)
            {
                NeighborCache source;
                int gridX;
                int gridZ;
                if (!onWorldTileGrid && (vx >= q || vz >= q))
                {
                    source = cache[tileId];
                    gridX = Math.Min(vx, q - 1);
                    gridZ = Math.Min(vz, q - 1);
                    report.RepeatedBorders.Add(
                        tileId + " (" + vx + "," + vz + "): non-grid map; repeat own edge 255");
                }
                else
                {
                    ResolveSample(
                        tileId,
                        tx,
                        ty,
                        vx,
                        vz,
                        q,
                        cache,
                        report.RepeatedBorders,
                        out source,
                        out gridX,
                        out gridZ);
                }

                TerrainHeightmapMeshBinding.HeightTexelForMeshGrid(
                    TerrainHeightmapMeshBinding.RetailBakeOrientation,
                    gridX, gridZ, source.Samples.Width, source.Samples.Height, out int iu, out int iv);

                float worldY = L2Ue2Terrain.HeightUu(
                    source.Samples.Texel(iu, iv),
                    source.LocationUu.z,
                    source.TerrainScaleUu.z) * VectorUtils.L2UuToUnity;
                heights[grid.VertexIndex(vx, vz)] = worldY - cornerY;
            }
        }

        return heights;
    }

    static void ResolveSample(
        string tileId,
        int tx,
        int ty,
        int vx,
        int vz,
        int q,
        Dictionary<string, NeighborCache> cache,
        List<string> repeatedBorders,
        out NeighborCache source,
        out int iu,
        out int iv)
    {
        int dX = 0;
        int dY = 0;
        iu = vx;
        iv = vz;

        if (vx < q && vz < q)
        {
            source = cache[tileId];
            return;
        }

        if (vz >= q && vx < q)
        {
            dX = +1;
            iv = 0;
            iu = vx;
        }
        else if (vx >= q && vz < q)
        {
            dY = +1;
            iu = 0;
            iv = vz;
        }
        else
        {
            dX = +1;
            dY = +1;
            iu = 0;
            iv = 0;
        }

        string neighborId = (tx + dX) + "_" + (ty + dY);
        if (TryGetCache(neighborId, cache, out source))
            return;

        string neighborInfoPath = L2InterludeMapPaths.TerrainInfo0AbsolutePath(neighborId);
        if (File.Exists(neighborInfoPath))
        {
            throw new InvalidOperationException(
                "[TerrainRetail] " + tileId + ": neighbour " + neighborId
                + " has TerrainInfo0 but heightmap could not be loaded; aborting bake.");
        }

        repeatedBorders.Add(tileId + " (" + vx + "," + vz + "): missing neighbour " + neighborId + "; repeat own edge 255");
        source = cache[tileId];
        iu = Math.Min(vx, q - 1);
        iv = Math.Min(vz, q - 1);
    }

    static bool TryGetCache(string neighborId, Dictionary<string, NeighborCache> cache, out NeighborCache entry)
    {
        if (cache.TryGetValue(neighborId, out entry))
            return true;

        string infoPath = L2InterludeMapPaths.TerrainInfo0AbsolutePath(neighborId);
        if (!File.Exists(infoPath))
        {
            entry = null;
            return false;
        }

        L2TerrainInfo info = L2TerrainInfoParser.ParseTerrainInfo0Geometry(neighborId);
        if (info == null || string.IsNullOrEmpty(info.terrainMapPath))
        {
            entry = null;
            return false;
        }

        try
        {
            var samples = TerrainHeightmapSamples.ReadBmp(info.terrainMapPath, neighborId);
            entry = new NeighborCache(info, samples);
            cache[neighborId] = entry;
            return true;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "[TerrainRetail] neighbour " + neighborId + ": heightmap could not be read; aborting bake.",
                ex);
        }
    }
}
#endif