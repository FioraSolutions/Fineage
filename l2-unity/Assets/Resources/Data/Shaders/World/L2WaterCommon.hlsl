#ifndef L2_WATER_COMMON_INCLUDED
#define L2_WATER_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "L2Modulate2XLighting.hlsl"

// Ertheia_water_sh, from Engine UTexOscillator::GetMatrix / UTexture::Tick.
// textureFactor is full BSPAmbient (not >>1). Color0 is unused.
// t0 = ocean-s (V pan, frozen after 1s, then ocn_rot). t1 and t3 = TexOscillator0.
// t2 and t4 = base1. Output alpha is t4.a * BSPAmbient.a (not *2).
float4 _L2BspAmbient;

TEXTURE2D(_WaterMap);
SAMPLER(sampler_WaterMap);
TEXTURE2D(_DetailMap);
SAMPLER(sampler_DetailMap);

CBUFFER_START(UnityPerMaterial)
    float4 _WaterMap_ST;
    float4 _DetailMap_ST;
    float _Cull;
    float _Cutoff;
    float _AtlasMode;
    float _UvFromMesh;
    float _AlphaFromDetail;
    float _ScaleU;
    float _ScaleV;
    float _OffsetU;
    float _OffsetV;
    float _PanU;
    float _PanV;
    float _Oscillate;
    float _OscUType;
    float _OscVType;
    float _OscURate;
    float _OscVRate;
    float _OscUPhase;
    float _OscVPhase;
    float _OscUAmp;
    float _OscVAmp;
    float _OscUOffset;
    float _OscVOffset;
CBUFFER_END

#define L2_WATER_PI 3.14159265
#define L2_WATER_TAU 6.28318530

float4 L2_WaterFactor()
{
    float4 bsp = _L2BspAmbient;
    bsp.rgb = L2_OrWhite(bsp.rgb);
    if (bsp.a < 0.001)
        bsp.a = 1.0;
    return bsp;
}

// Ertheia_watersheet01 is 1000x1000 UU with UV 0-1.
// Unity X = UE Y, Unity Z = UE X. On that sheet u grows toward -Z and v toward +X.
// WaterSurface.mesh UVs are 0-1 across the whole sea, so mesh UV would stretch one frame
// over the map. This scale is one ocean tile per 1000 UU. The fragment keeps the
// fractional tile, then runs pan and ocn_rot inside it.
float2 L2_WaterSheetUv(float3 positionWS)
{
    return float2(-positionWS.z, positionWS.x) * (52.5 / 1000.0);
}

// One axis of a UE2 TexOscillator. GPU twin of L2Ue2MaterialChain.ApplyOsc:
// same switch, same units, pinned by the same edit-mode test.
//   OT_Pan:           offset += amp * sin(2*pi*(phase + rate*t)); U/VOffset are not added
//                     (live ocean-s capture: V rate 0.05, phase 0.3, amp 0.05 -> 0.040451 at t=1).
//   OT_Stretch:       scale  *= offset + amp * sin(2*pi*(phase + rate*t)).
//   OT_StretchRepeat: scale  *= 1 + amp * sin(2*pi*phase + pi*frac(rate*t)).
//   OT_Jitter:        deterministic hash of the same sine (UE2 uses appFrand).
void L2_Ue2OscAxis(float time, float type, float rate, float phase, float amp, float baseOffset,
                   inout float offset, inout float scale)
{
    float s = sin(L2_WATER_TAU * frac(phase + time * rate));
    if (type < 0.5)
        offset += amp * s;
    else if (type < 1.5)
        scale *= baseOffset + amp * s;
    else if (type < 2.5)
        scale *= 1.0 + amp * sin(phase * L2_WATER_TAU + frac(time * rate) * L2_WATER_PI);
    else
    {
        float n = frac(s * 43758.5453);
        offset += amp * (n * 2.0 - 1.0);
    }
}

// OT_Pan alone, for the one modifier whose props are not in the corpus (ocean-s below).
float L2_WaterPan(float time, float rate, float phase, float amplitude)
{
    float offset = 0.0;
    float scale = 1.0;
    L2_Ue2OscAxis(time, 0.0, rate, phase, amplitude, 0.0, offset, scale);
    return offset;
}

// ocean-s (FX_E_T.WaterSurfaceShaderSet, TexOscillatorTriggered). umodel cannot
// print this class, so ocn_s.props.txt says Material1 = None; the lossless
// Cruma dump has: StopAfterPeriod 0.05, V OT_Pan rate 0.05 phase 0.3 amp 0.05,
// U OT_StretchRepeat (amplitude 0 in the live GetMatrix), U/VOffset 10,
// Material = ocn_rot. Triggered clamp: StopAfterPeriod / max(rate) = 1 s, then
// the matrix freezes. At t = 1 the V translation is 0.040451 (live capture).
float2 L2_WaterOceanS(float2 uv, float time)
{
    float t = min(time, 1.0);
    float ov = L2_WaterPan(t, 0.05, 0.3, 0.05);
    return float2(uv.x, uv.y + ov);
}

// ocn_rot: TR_FixedRotation, Rotation Yaw = 4096 (1/16 turn), offsets 0.
// Saved matrix, row-vector (u,v) * R.
float2 L2_WaterRotate(float2 uv)
{
    const float c = 0.923880;
    const float s = 0.382683;
    return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
}

// ocean011..ocean030: AnimNext chain, ocean011 MaxFrameRate = 9, TotalFrameNum = 20
// (lossless FX_E_T dump). ocean_atlas.png: 5 columns, 4 rows, frame 0 = ocean011
// at the top of the PNG.
#define L2_WATER_ATLAS_FPS 9.0
#define L2_WATER_ATLAS_FRAMES 20.0

// Sample one ocean frame at the continuous (wrapping) coordinate c. The gradient
// comes from c itself, not from the per-frame atlas cell, so the tile wrap does
// not drop to the smallest mip and draw a seam every 256 UU.
half4 L2_WaterAtlasSample(float2 c, float time)
{
    float2 g = frac(c);
    float frame = floor(time * L2_WATER_ATLAS_FPS);
    frame = frame - L2_WATER_ATLAS_FRAMES * floor(frame / L2_WATER_ATLAS_FRAMES);
    float col = frame - 5.0 * floor(frame / 5.0);
    float row = floor(frame / 5.0);
    float2 atlasUv = float2((col + g.x) / 5.0, 1.0 - (row + 1.0 - g.y) / 4.0);
    float2 scale = float2(1.0 / 5.0, 1.0 / 4.0);
    return SAMPLE_TEXTURE2D_GRAD(_WaterMap, sampler_WaterMap, atlasUv, ddx(c) * scale, ddy(c) * scale);
}

// Stage alpha through base1 weights the third ocean add. Output alpha is base1.a.
half4 L2_WaterCombine(half4 c0, half4 c1, half4 baseMap, half4 c3, float4 factor)
{
    half3 rgb = c0.rgb * c1.rgb;
    half aw = c0.a;
    rgb = saturate(rgb + baseMap.rgb);
    aw *= baseMap.a;
    rgb = saturate(rgb + aw * c3.rgb);
    half a = baseMap.a * (half)factor.a;
    rgb = saturate(rgb * (half3)factor.rgb * (half)2.0);
    return half4(rgb, a);
}

// The UE2 UvMod -> sample transform that L2Ue2MaterialChain.SampleUv produces on
// the CPU (TexPanner pan, TexScaler scale/offset, TexOscillator), evaluated here
// so water pan/oscillate runs on the GPU. The material values are written from
// the props chain by L2WaterMaterial.ApplyUvMod.
float2 L2_WaterUvTransform(float2 uv, float time)
{
    float2 result = float2(uv.x * _ScaleU + _OffsetU + _PanU * time,
                           uv.y * _ScaleV + _OffsetV + _PanV * time);
    if (_Oscillate < 0.5)
        return result;
    float scaleU = _ScaleU;
    float scaleV = _ScaleV;
    float offU = _OffsetU + _PanU * time;
    float offV = _OffsetV + _PanV * time;
    L2_Ue2OscAxis(time, _OscUType, _OscURate, _OscUPhase, _OscUAmp, _OscUOffset, offU, scaleU);
    L2_Ue2OscAxis(time, _OscVType, _OscVRate, _OscVPhase, _OscVAmp, _OscVOffset, offV, scaleV);
    return float2(uv.x * scaleU + offU, uv.y * scaleV + offV);
}

// One water pixel for the whole family.
// Atlas mode (WaterShader01): Diffuse = reflection(TexOscillator0, com(ocn_s, base1)),
//   ocn_s = ocean-s(ocn_rot(ocean011)) * TexOscillator0(ocean011). Stage 0 is the
//   ocean-s/ocn_rot layer, stage 1 and 3 are TexOscillator0 (its props are on the
//   material: _Osc*), base1 is the Opacity slot and the alpha.
// Sheet mode: the sheet itself, moved by the dumped TexPanner/TexOscillator,
//   alpha from _DetailMap (original Opacity slot) or the sheet.
half4 L2_WaterSample(float2 uv, float time)
{
    if (_AtlasMode > 0.5)
    {
        float2 c0uv = L2_WaterRotate(L2_WaterOceanS(uv, time));
        float2 c1uv = L2_WaterUvTransform(uv, time);
        half4 c0 = L2_WaterAtlasSample(c0uv, time);
        half4 c1 = L2_WaterAtlasSample(c1uv, time);
        // base1 is an 8x8 constant texel (43,57,60,150); one sample is the whole map.
        half4 baseMap = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, float2(0.5, 0.5));
        return L2_WaterCombine(c0, c1, baseMap, c1, L2_WaterFactor());
    }

    // The sheet UV is continuous: the brush projection already tiles it, and the
    // pan must not jump at every unit boundary.
    float2 transformed = L2_WaterUvTransform(uv, time);
    half4 sheet = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, transformed);
    half4 mask = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, transformed);
    half4 factor = L2_WaterFactor();
    half a = (_AlphaFromDetail > 0.5 ? mask.a : sheet.a) * (half)factor.a;
    half3 rgb = saturate(sheet.rgb * (half3)factor.rgb * (half)2.0);
    return half4(rgb, a);
}

#endif
