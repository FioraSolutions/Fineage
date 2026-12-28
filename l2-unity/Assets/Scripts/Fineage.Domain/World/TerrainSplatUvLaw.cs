using System;

/// <summary>
/// CPU mirror of <c>L2_TerrainSplatUv</c> in <c>L2TerrainCommon.hlsl</c>.
/// <paramref name="sheetW"/> / <paramref name="sheetH"/> are heightmap vertex counts
/// (same as <c>_L2TerrainSplatGrid.xy</c>). Deco archives store the same number in
/// <c>QuadsX</c>/<c>QuadsY</c> despite the field name.
/// </summary>
public static class TerrainSplatUvLaw
{
    public static void SplatUv(
        float meshU, float meshV,
        int sheetW, int sheetH, int maskW, int maskH,
        out float splatU, out float splatV)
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
        float gridX = u * (sheetX - 1f);
        float gridY = v * (sheetY - 1f);
        float texelX = Math.Min(gridX * maskXF / sheetX, maskXF - 1f);
        float texelY = Math.Min(gridY * maskYF / sheetY, maskYF - 1f);
        texelY = (maskYF - 1f) - texelY;
        splatU = (texelX + 0.5f) / maskXF;
        splatV = (texelY + 0.5f) / maskYF;
    }
}