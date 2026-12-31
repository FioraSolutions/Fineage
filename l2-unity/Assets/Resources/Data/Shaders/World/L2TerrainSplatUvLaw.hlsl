#ifndef L2_TERRAIN_SPLAT_UV_LAW_INCLUDED
#define L2_TERRAIN_SPLAT_UV_LAW_INCLUDED

// Shared by URP terrain shaders and the EditMode CG probe (must not pull URP texture macros).
// CPU mirror: TerrainSplatUvLaw.cs
float2 L2_TerrainSplatUv(float2 meshUv, float4 splatGrid)
{
    float2 uv = meshUv - 0.5;
    uv = float2(uv.y, uv.x);
    uv += 0.5;

    float2 sheet = max(splatGrid.xy, float2(2.0, 2.0));
    float2 mask = max(splatGrid.zw, float2(1.0, 1.0));

    bool retailLattice = (int(sheet.x) & 255) == 1 && sheet.x > 256.0 && sheet.x == sheet.y;
    float2 grid = retailLattice ? (uv * sheet) : (uv * (sheet - 1.0));
    float2 texel = min(grid * mask / sheet, mask - 1.0);
    texel.y = (mask.y - 1.0) - texel.y;
    return (texel + 0.5) / mask;
}

#endif