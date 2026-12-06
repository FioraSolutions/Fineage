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

// OT_Pan. Phase is in cycles. sin(2*pi*(phase + frac(time*rate))) * amplitude.
float L2_WaterPan(float time, float rate, float phase, float amplitude)
{
    float cycle = frac(phase + time * rate);
    return amplitude * sin(L2_WATER_TAU * cycle);
}

// OT_StretchRepeat. Phase uses 2*pi, the fractional time uses pi.
float L2_WaterStretchRepeat(float time, float rate, float phase, float amplitude)
{
    float s = sin(phase * L2_WATER_TAU + frac(time * rate) * L2_WATER_PI);
    return 1.0 + amplitude * s;
}

// One axis of a UE2 TexOscillator, same switch and units as
// L2Ue2MaterialChain.ApplyOsc. baseOffset is the op's UOffset/VOffset.
void L2_WaterOscAxis(float time, float type, float rate, float phase, float amp, float baseOffset,
                     inout float offset, inout float scale)
{
    float s = sin(time * rate + phase);
    if (type < 0.5)
        offset += baseOffset + amp * s;
    else if (type < 1.5)
        scale *= baseOffset + amp * s;
    else if (type < 2.5)
        scale *= abs(baseOffset + amp * s);
    else
    {
        // OT_Jitter, deterministic per time the same way the CPU path is.
        float n = frac(sin(time * rate + phase) * 43758.5453);
        offset += baseOffset + amp * (n * 2.0 - 1.0);
    }
}

// TexOscillator0: both axes OT_Pan, rate 0.1, phase 0.1, amplitude 0.05. Offsets 0.
float2 L2_WaterOscillator0(float2 uv, float time)
{
    float o = L2_WaterPan(time, 0.1, 0.1, 0.05);
    return uv + o;
}

// ocean-s live GetMatrix (WaterLog 2026-09-22):
// U OT_StretchRepeat rate 0 amp 0, so U stays 1.
// V OT_Pan rate 0.05 phase 0.3 amp 0.05.
// Triggered clamp: StopAfterPeriod 0.05 / max(rate) 0.05 = 1s, then the
// matrix freezes. At t=1, ZPlane.Y = 0.040451.
// UOffset/VOffset 10 stay on the object and are not in the returned matrix.
float2 L2_WaterOceanS(float2 uv, float time)
{
    float t = min(time, 1.0);
    float ov = L2_WaterPan(t, 0.05, 0.3, 0.05);
    return float2(uv.x, uv.y + ov);
}

// ocn_rot Yaw=4096. Saved matrix, row-vector (u,v) * R.
float2 L2_WaterRotate(float2 uv)
{
    const float c = 0.923880;
    const float s = 0.382683;
    return float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
}

// ocean_atlas.png: 5 columns, 4 rows, frame 0 is ocean011 at the top of the PNG.
float2 L2_WaterAtlasUv(float2 uv, float time)
{
    float2 g = frac(uv);
    float frame = floor(time * 9.0);
    frame = frame - 20.0 * floor(frame / 20.0);
    float col = frame - 5.0 * floor(frame / 5.0);
    float row = floor(frame / 5.0);
    return float2((col + g.x) / 5.0, 1.0 - (row + 1.0 - g.y) / 4.0);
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
// the CPU, evaluated here so water pan/oscillate runs on the GPU.
float2 L2_WaterUvTransform(float2 uv, float time)
{
    float2 result = float2(uv.x * _ScaleU + _OffsetU + _PanU * time,
                           uv.y * _ScaleV + _OffsetV + _PanV * time);
    if (_Oscillate < 0.5)
        return result;
    float scaleU = _ScaleU;
    float scaleV = _ScaleV;
    float offU = result.x;
    float offV = result.y;
    L2_WaterOscAxis(time, _OscUType, _OscURate, _OscUPhase, _OscUAmp, _OscUOffset, offU, scaleU);
    L2_WaterOscAxis(time, _OscVType, _OscVRate, _OscVPhase, _OscVAmp, _OscVOffset, offV, scaleV);
    return float2(offU, offV);
}

// One water pixel for the whole family.
// Atlas mode: two ocean-atlas samples (WaterShader01 Diffuse chain), alpha from base1.
// Sheet mode: the sheet itself, moved by the dumped TexPanner/TexOscillator offsets,
//             alpha from _DetailMap (original Opacity slot) or the sheet.
half4 L2_WaterSample(float2 uv, float time)
{
    if (_AtlasMode > 0.5)
    {
        float2 local = frac(uv);
        float2 uv0 = L2_WaterAtlasUv(L2_WaterRotate(L2_WaterOceanS(local, time)), time);
        float2 uv1 = L2_WaterAtlasUv(L2_WaterOscillator0(local, time), time);
        half4 c0 = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, uv0);
        half4 c1 = SAMPLE_TEXTURE2D(_WaterMap, sampler_WaterMap, uv1);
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
