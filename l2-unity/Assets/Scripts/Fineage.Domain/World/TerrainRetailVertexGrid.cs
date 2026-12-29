using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Retail Interlude terrain sheet as a 257×257 vertex grid over a 256×256 heightmap:
/// one texel per interior vertex, plus a shared border row/column from the neighbour texel 0.
/// Quads are 256×256; mesh UV is <c>i/256</c>, not <c>i/255</c>. Placement extent still follows
/// the heightmap pixel count via <see cref="Heightmap"/>.
/// </summary>
public readonly struct TerrainRetailVertexGrid
{
    public readonly TerrainGridSpec Heightmap;

    public TerrainRetailVertexGrid(TerrainGridSpec heightmap)
    {
        if (heightmap.Width < 2 || heightmap.Height < 2)
            throw new System.ArgumentException("[TerrainRetail] heightmap must be at least 2×2.");
        Heightmap = heightmap;
    }

    public static TerrainRetailVertexGrid FromHeightmap(TerrainGridSpec heightmap) => new TerrainRetailVertexGrid(heightmap);

    public int VertexWidth => Heightmap.Width + 1;
    public int VertexHeight => Heightmap.Height + 1;
    public int VertexCount => VertexWidth * VertexHeight;
    public int QuadsX => Heightmap.Width;
    public int QuadsY => Heightmap.Height;

    public IndexFormat IndexFormat => VertexCount <= 0xFFFF ? IndexFormat.UInt16 : IndexFormat.UInt32;

    /// <summary>Mesh UV for grid vertex (x, z); hits 1.0 on the shared neighbour row/col.</summary>
    public Vector2 MeshUv(int x, int z)
    {
        return new Vector2((float)x / QuadsX, (float)z / QuadsY);
    }

    public Vector2 MaskUv(Vector2 uv, int maskWidth, int maskHeight)
    {
        return Heightmap.MaskUv(uv, maskWidth, maskHeight);
    }

    public Vector3 SheetSizeUu(Vector3 terrainScaleUu) => Heightmap.SheetSizeUu(terrainScaleUu);

    public int VertexIndex(int x, int z) => z * VertexWidth + x;
}