#ifndef L2_TERRAIN_COMMON_INCLUDED
#define L2_TERRAIN_COMMON_INCLUDED

// Color UV: projected world UU / (layer Scale * UScale). _Layer_UV.xy is that repeat.
// .zw is UPan/VPan. Height (UE Z) is a separate interpolator so XZ/YZ cliffs project.
// Splat UV: mesh UV0 rotated 90° around 0.5, then the grid law
//   grid  = uv * (sheetSize - 1)          // the tile's quad span, 255 for a 256px heightmap
//   texel = grid * maskSize / sheetSize    // alpha-map texel under that grid point
//   uv    = (texel + 0.5) / maskSize       // texel centre, so both sheet edges sample inside
// sheetSize and maskSize come from _L2TerrainSplatGrid, set by the bake from TerrainGridSpec
// (xy = sheet width/height, zw = alpha-map width/height). There is no fixed 254/256 here.
// Overlay alphamap: Texture2DArray slice i = official layer i+1, mask in .r.
// Overlay count is the array depth, not a fixed slice cap.
//
// UnTerrain.cpp:
//   TriangulateLayer(pass) — one triangle list per layer, not the full tile.
//   PassShouldRenderTriangle + IsTriangleAll(this, 0) — skip if this layer is 0.
//   IsTriangleAll(later, 255) — skip if a later layer is fully opaque.
//   GetLayerAlpha / GetAlpha_DXT — raw 0..255, no extra scale.
// Pixel version of that cull (full mesh still submitted).

// Sun grid from L2unpacker Output/ExtractStoredIntensity.java (sector windows).
// Origin and pixel act set per tile by L2TerrainIntensityMap.Push: every shipped tile
// carries its own TIntMap, so the grid is a tile property, not a world constant.
// The ray rebake (terrain-normals) is the emergency fallback only.
float4 _L2TerrainIntensityOrigin;
// xy = atlas width/height in cells. The mosaic is not square once tiles differ on X and Y.
float4 _L2TerrainIntensitySize;
TEXTURE2D(_L2TerrainIntensityMap);
// 0 while no streamed tile has a grid: the editor/lobby preview then uses the LUT scalar.
// A clamped edge cell would paint a whole tile one shade, so "no data" must be distinct.
float _L2TerrainIntensityValid;

void L2_TerrainIntensityCell(float2 worldUu, float4 origin, float4 size, out float gx, out float gy)
{
    float cell = max(origin.z, 1.0);
    gx = (worldUu.y - origin.x) / cell;
    gy = (worldUu.x - origin.y) / cell;
}

bool L2_TerrainIntensityInside(float gx, float gy, float4 size)
{
    return gx >= 0.0 && gy >= 0.0 && gx <= size.x - 1.0 && gy <= size.y - 1.0;
}

// .r is the intensity byte. .g is 1 when a loaded tile's grid covers this point, 0 when
// the atlas has no coverage there (a seam outside every active tile).
float4 L2_TerrainIntensitySample(float2 worldUu)
{
    if (_L2TerrainIntensityValid < 0.5)
        return float4(_L2TerrainIntensity, 0.0, 0.0, 1.0);

    float gx;
    float gy;
    L2_TerrainIntensityCell(worldUu, _L2TerrainIntensityOrigin, _L2TerrainIntensitySize, gx, gy);
    if (!L2_TerrainIntensityInside(gx, gy, _L2TerrainIntensitySize))
        return float4(0.0, 0.0, 0.0, 1.0);

    float2 uv = (float2(gx, gy) + 0.5) / max(_L2TerrainIntensitySize.xy, float2(1.0, 1.0));
    float4 sample = SAMPLE_TEXTURE2D_LOD(_L2TerrainIntensityMap, sampler_PointClamp, uv, 0);
    return float4(sample.r, sample.g >= 0.5 ? 1.0 : 0.0, 0.0, 1.0);
}

float L2_TerrainIntensityAt(float2 worldUu)
{
    return L2_TerrainIntensitySample(worldUu).r;
}

float2 L2_TerrainIntensityUv(float2 worldUu)
{
    float gx;
    float gy;
    L2_TerrainIntensityCell(worldUu, _L2TerrainIntensityOrigin, _L2TerrainIntensitySize, gx, gy);
    return (float2(gx, gy) + 0.5) / max(_L2TerrainIntensitySize.xy, float2(1.0, 1.0));
}

// Blue: cell has no capture, brightness is the LUT fill.
// Dark red: cell was captured and its intensity byte is 0.
// Green: cell was captured with a nonzero byte. Brighter means a larger byte.
float3 L2_TerrainLightDebugColor(float2 worldUu)
{
    float4 sampleUv = L2_TerrainIntensitySample(worldUu);
    if (sampleUv.g < 0.5)
        return float3(0.12, 0.35, 0.95);
    if (sampleUv.r < (0.5 / 255.0))
        return float3(0.55, 0.04, 0.04);
    return float3(0.05, saturate(sampleUv.r * 2.0), 0.06);
}

// worldUu is official UU on Unity XZ (already * 52.5): .x = Unity X = UE Y, .y = Unity Z = UE X.
// heightUu is Unity Y * 52.5 = UE Z. repeatUv.xy is layer Scale * UScale/VScale (UU per repeat).
// A zero repeat is an authoring error logged when the material is built. The 1e-4 floor
// only keeps the division finite; it is not a 128 UU stand-in.
// texRotUu is TextureRotation (65536 = 360°). axis is TEXMAPAXIS_XY/XZ/YZ (0/1/2).
// Keep this in lockstep with L2TerrainLayerUv.Sample.
float2 L2_TerrainLayerUv(float2 worldUu, float heightUu, float4 repeatUv, float texRotUu, float axis)
{
    float2 s = max(repeatUv.xy, float2(1e-4, 1e-4));
    float2 plane;
    if (axis >= 1.5)
        plane = float2(worldUu.x, heightUu);
    else if (axis >= 0.5)
        plane = float2(worldUu.y, heightUu);
    else
        plane = worldUu.yx;
    float2 uv = plane / s;
    uv += repeatUv.zw;
    if (abs(texRotUu) > 0.5)
    {
        float a = texRotUu * (6.28318530718 / 65536.0);
        float c = cos(a);
        float srot = sin(a);
        uv = float2(uv.x * c - uv.y * srot, uv.x * srot + uv.y * c);
    }
    return uv;
}

// Mesh UV0 is the grid coordinate normalised per axis (x / (W-1), z / (H-1)), and the
// sheet's alpha-map mapping is one tile per axis (TerrainInfo ToMaskmap). The official
// overlay UV is therefore
//     grid  = uv * (sheetSize - 1)        // quad span of the tile, 255 for a 256px heightmap
//     texel = grid * maskSize / sheetSize  // mask texel under that grid point
//     uv    = (texel + 0.5) / maskSize     // texel centre, so both sheet edges sample inside
// with texel clamped into the mask. For a mask the size of the heightmap this is exactly
// (uv * (W-1) + 0.5) / maskSize. The mesh does not need to know the mask size and the
// shader does not need a constant: both axes come from the material, from TerrainGridSpec.
// splatGrid is _L2TerrainSplatGrid: xy = heightmap size (vertices), zw = alpha-map size (texels).
float2 L2_TerrainSplatUv(float2 meshUv, float4 splatGrid)
{
    // Mesh UV0 -> official terrain axes: Unity X is UE Y and Unity Z is UE X (transpose only).
    // Mask texels use UE top-origin row 0; scale to texel indices first, then V-flip in texel space.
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
