using System;

/// <summary>
/// CPU mirror of <c>L2_TerrainSplatUv</c> in <c>L2TerrainCommon.hlsl</c>.
/// <paramref name="sheetW"/> / <paramref name="sheetH"/> are heightmap vertex counts
/// (same as <c>_L2TerrainSplatGrid.xy</c>). Deco archives store the same number in
/// <c>QuadsX</c>/<c>QuadsY</c> despite the field name.
/// </summary>
public static class TerrainSplatUvLaw
{
    public static bool UsesRetailVertexLattice(int sheetVertexW, int sheetVertexH) =>
        sheetVertexW == sheetVertexH && sheetVertexW > 256 && (sheetVertexW & 255) == 1;

    public static void SplatTexel(
        float meshU, float meshV,
        int sheetW, int sheetH, int maskW, int maskH,
        out int texelX, out int texelY)
    {
        ComputeTexel(meshU, meshV, sheetW, sheetH, maskW, maskH, out float tx, out float ty);
        texelX = ClampTexelIndex((int)Math.Floor(tx + 1e-4), maskW);
        texelY = ClampTexelIndex((int)Math.Floor(ty + 1e-4), maskH);
    }

    public static void SplatUv(
        float meshU, float meshV,
        int sheetW, int sheetH, int maskW, int maskH,
        out float splatU, out float splatV)
    {
        ComputeTexel(meshU, meshV, sheetW, sheetH, maskW, maskH, out float texelX, out float texelY);
        float maskXF = Math.Max(maskW, 1);
        float maskYF = Math.Max(maskH, 1);
        splatU = (texelX + 0.5f) / maskXF;
        splatV = (texelY + 0.5f) / maskYF;
    }

    static void ComputeTexel(
        float meshU, float meshV,
        int sheetW, int sheetH, int maskW, int maskH,
        out float texelX, out float texelY)
    {
        float u = meshU - 0.5f;
        float v = meshV - 0.5f;
        float tu = v;
        float tv = u;
        u = tu + 0.5f;
        v = tv + 0.5f;

        float sheetX = Math.Max(sheetW, 2);
        float sheetY = Math.Max(sheetH, 2);
        float maskXF = Math.Max(maskW, 1);
        float maskYF = Math.Max(maskH, 1);
        bool retail = UsesRetailVertexLattice(sheetW, sheetH);
        float gridX = retail ? u * sheetX : u * (sheetX - 1f);
        float gridY = retail ? v * sheetY : v * (sheetY - 1f);
        texelX = Math.Min(gridX * maskXF / sheetX, maskXF - 1f);
        texelY = Math.Min(gridY * maskYF / sheetY, maskYF - 1f);
        texelY = (maskYF - 1f) - texelY;
    }

    static int ClampTexelIndex(int index, int maskSize)
    {
        int max = maskSize - 1;
        if (index < 0) return 0;
        if (index > max) return max;
        return index;
    }
}