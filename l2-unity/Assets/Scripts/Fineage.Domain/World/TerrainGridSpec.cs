using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One UE2 <c>TerrainInfo</c> sheet described as a vertex grid. The heightmap is the
/// sheet: one heightmap pixel is one terrain vertex. A 256x256 heightmap therefore has
/// 256x256 = 65,536 vertices and 255x255 = 65,025 quads.
///
/// This is the only place the numbers live. The mesh builder, the quad-visibility reader,
/// the alpha-map sampler and the shader property set by the bake all come from here; no
/// file hardcodes 254/255/256 and nothing guesses a size when the heightmap cannot be read.
/// </summary>
public readonly struct TerrainGridSpec
{
    /// <summary>Heightmap pixels across (UE U). Equals the vertex column count.</summary>
    public readonly int Width;

    /// <summary>Heightmap pixels down (UE V). Equals the vertex row count.</summary>
    public readonly int Height;

    public TerrainGridSpec(int width, int height)
    {
        if (width < 2 || height < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "[TerrainGrid] a terrain sheet needs at least 2x2 heightmap pixels to form one quad, got "
                + width + "x" + height + ".");
        }

        Width = width;
        Height = height;
    }

    public int VertexCount => Width * Height;

    /// <summary>Quads along UE U (heightmap columns minus one).</summary>
    public int QuadsX => Width - 1;

    /// <summary>Quads along UE V (heightmap rows minus one).</summary>
    public int QuadsY => Height - 1;

    /// <summary>
    /// A 65,536-vertex sheet addresses vertex 65,535 (0xFFFF), which a 16-bit index buffer
    /// cannot represent, so the format has to be chosen from the vertex count and assigned
    /// before the mesh is populated.
    /// </summary>
    public IndexFormat IndexFormat =>
        VertexCount <= 0xFFFF ? IndexFormat.UInt16 : IndexFormat.UInt32;

    /// <summary>Mesh UV for grid vertex (x, z). Both ranges are [0, 1] and hit 1 on the last vertex.</summary>
    public Vector2 MeshUv(int x, int z)
    {
        return new Vector2((float)x / QuadsX, (float)z / QuadsY);
    }

    /// <summary>
    /// Alpha-map UV for sheet fraction <paramref name="uv"/>, for a mask of
    /// <paramref name="maskWidth"/> x <paramref name="maskHeight"/> texels covering the
    /// whole sheet (TerrainInfo <c>ToMaskmap</c> spans exactly one tile per axis).
    ///
    /// This is the same law as <c>L2_TerrainSplatUv</c> in L2TerrainCommon.hlsl, term for
    /// term: grid point <c>uv * (sheet - 1)</c>, mask texel <c>grid * mask / sheet</c>
    /// clamped into the mask, sampled at its centre <c>(texel + 0.5) / mask</c>. For a mask
    /// the size of the heightmap a vertex lands exactly on its own texel centre, and a mask
    /// of another size is mapped by sheet fraction, not by grid index.
    /// </summary>
    public Vector2 MaskUv(Vector2 uv, int maskWidth, int maskHeight)
    {
        float gridX = uv.x * QuadsX;
        float gridY = uv.y * QuadsY;
        float texelX = Mathf.Min(gridX * maskWidth / (float)Width, maskWidth - 1);
        float texelY = Mathf.Min(gridY * maskHeight / (float)Height, maskHeight - 1);
        return new Vector2(
            (texelX + 0.5f) / maskWidth,
            (texelY + 0.5f) / maskHeight);
    }

    /// <summary>
    /// Sheet extent in Unreal units (UE X, Y, Z): heightmap pixels times the per-pixel
    /// <c>TerrainScale</c>, never quads times scale. A 256x256 heightmap at scale (64, 64, 128) is
    /// 16384 x 16384 x 32768, not 16320 x 16320: a 255-based extent pulls every tile one quad short
    /// and brings the seams back. <c>QuadsX</c>/<c>QuadsY</c> describe the mesh grid, not the sheet.
    /// </summary>
    public Vector3 SheetSizeUu(Vector3 terrainScaleUu)
    {
        return new Vector3(Width * terrainScaleUu.x, Height * terrainScaleUu.y, Width * terrainScaleUu.z);
    }

    /// <summary>
    /// Read the sheet size from the tile heightmap. The BMP header states the pixel size;
    /// the payload must hold exactly one 16-bit sample per pixel. Anything else names the
    /// tile and the path and throws — a sheet is never built from a guessed size.
    /// </summary>
    public static TerrainGridSpec ReadHeightmap(string assetRelativePath, string tileId)
    {
        string who = string.IsNullOrEmpty(tileId) ? "(unknown tile)" : tileId;
        if (string.IsNullOrEmpty(assetRelativePath))
        {
            throw new InvalidDataException(
                "[TerrainGrid] " + who + ": TerrainInfo has no TerrainMap heightmap path; "
                + "the sheet size cannot be resolved.");
        }

        string fullPath = ResolveExistingPath(assetRelativePath);
        if (fullPath == null)
        {
            throw new FileNotFoundException(
                "[TerrainGrid] " + who + ": heightmap " + assetRelativePath + " is missing under "
                + Path.Combine(Application.dataPath, "..")
                + "; the sheet size cannot be resolved.", assetRelativePath);
        }

        byte[] header = new byte[54];
        int read;
        using (var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read))
        {
            read = stream.Read(header, 0, header.Length);
        }
        if (read < 54 || header[0] != (byte)'B' || header[1] != (byte)'M')
        {
            throw new InvalidDataException(
                "[TerrainGrid] " + who + ": heightmap " + assetRelativePath + " (" + fullPath
                + ") is not a BMP; the sheet size cannot be resolved.");
        }

        int width = BitConverter.ToInt32(header, 18);
        int height = BitConverter.ToInt32(header, 22);
        int bitsPerPixel = BitConverter.ToInt16(header, 28);
        // A negative height is a top-down BMP. UE2 writes bottom-up; accept either, use |h|.
        if (height < 0)
            height = -height;

        if (width < 2 || height < 2)
        {
            throw new InvalidDataException(
                "[TerrainGrid] " + who + ": heightmap " + assetRelativePath + " states "
                + width + "x" + height + " pixels, which cannot form a terrain quad grid.");
        }
        if (bitsPerPixel != 16)
        {
            throw new InvalidDataException(
                "[TerrainGrid] " + who + ": heightmap " + assetRelativePath + " is "
                + bitsPerPixel + " bpp, UE2 terrain Height.bmp is 16 bpp.");
        }

        long payload = new FileInfo(fullPath).Length - BitConverter.ToInt32(header, 10);
        long expected = (long)width * height * 2;
        if (payload != expected)
        {
            throw new InvalidDataException(
                "[TerrainGrid] " + who + ": heightmap " + assetRelativePath + " has " + payload
                + " payload bytes, expected " + expected + " for " + width + "x" + height
                + " 16-bit samples.");
        }

        return new TerrainGridSpec(width, height);
    }

    /// <summary>
    /// The heightmap path as written into TerrainInfo keeps the dump's package spelling
    /// (<c>Height.16_24.bmp</c>), while Unity's asset folders are matched case-insensitively
    /// by <c>TextureUtils.GetHeightMapPath</c>. Resolve the same way: try the literal path,
    /// then the case-insensitive folder/file match. Returns null when nothing matches, so the
    /// caller can name the tile and the path instead of guessing a size.
    /// </summary>
    static string ResolveExistingPath(string assetRelativePath)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string literal = Path.GetFullPath(Path.Combine(root, assetRelativePath));
        if (File.Exists(literal))
            return literal;

        string directory = Path.GetDirectoryName(literal);
        string fileName = Path.GetFileName(literal);
        if (directory == null || !Directory.Exists(directory))
            return null;
        foreach (string candidate in Directory.GetFiles(directory, "*.bmp"))
        {
            if (string.Equals(Path.GetFileName(candidate), fileName, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }
        return null;
    }

    public override string ToString()
    {
        return Width + "x" + Height + " vertices, " + QuadsX + "x" + QuadsY + " quads, " + IndexFormat;
    }
}
