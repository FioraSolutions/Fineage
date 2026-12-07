#ifndef L2_TREE_COMMON_INCLUDED
#define L2_TREE_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "L2Modulate2XLighting.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float _Cull;
    float _Cutoff;
    float _L2HasSunMask;
    // Original: UStaticMesh.bSwayObject + Frequency=15.0 on every tree package.
    // Amplitude in degrees around the mesh pivot; 0 = planted (bark, stumps).
    float _SwayAmplitude;
    // Original UStaticMesh.Frequency, kept verbatim (15 on the shipped trees). The shader
    // scales it against that 15; it is NOT a raw hertz value.
    float _SwaySpeed;
    // UE2 TreatAsTwoSided / ZWrite / OutputBlending live in the leaf material props. Declared here so the
    // bark and leaf shaders keep one UnityPerMaterial layout (a mismatch breaks the SRP
    // batcher); bark simply never flips its normal.
    float _L2TreatAsTwoSided;
    float _ZWrite;
    float _SrcBlend;
    float _DstBlend;
CBUFFER_END

// One wind for the whole world (L2WorldWind). xy = direction, z = strength, w = speed.
// Declared outside UnityPerMaterial because it is a Shader.SetGlobalVector value.
float4 _L2WindDirection;
float4 _L2WindVector;

float2 L2_TreeUv(float2 uv)
{
    float4 st = _BaseMap_ST;
    if (abs(st.x) + abs(st.y) < 0.0001)
        st = float4(1, 1, 0, 0);
    return uv * st.xy + st.zw;
}

float4 L2_TreeVertexColor(float4 color)
{
    float3 vtx = color.rgb;
    if (max(max(vtx.r, vtx.g), vtx.b) < 0.001)
        vtx = float3(1, 1, 1);
    float vtxA = color.a;
    if (vtxA < 0.001)
        vtxA = 1.0;
    return float4(vtx, vtxA);
}

// Foliage Color0 = vertex * (StaticMeshAmbient>>1 + direct sun). GPU: tex * Color0 * 2.
float3 L2_TreeColorRgb(float3 texRgb, float3 vertexRgb, float3 sun, float viewAbsZ)
{
    float3 ambient = L2_OrWhite(_L2StaticMeshAmbient.rgb);
    float3 color0 = saturate(vertexRgb * (ambient * 0.5 + sun));
    return L2_LinearFog(L2_Modulate2X(texRgb * _BaseColor.rgb, color0), viewAbsZ);
}

// UE2 sways a StaticMesh by rotating the actor around its pivot (AActor.SwayRotationOrig),
// gated by UStaticMesh.bSwayObject. A rotation has no painted mask: the weight of a vertex
// IS its distance from the pivot, so the trunk foot stays planted and the crown travels.
// Both passes of a tree use this one function, so shadows and occlusion cannot drift away
// from the visible crown.
float3 L2_TreeSwayWorld(float3 positionWS, float3 pivotWS)
{
    // No branch: a zero amplitude/strength collapses the angle to 0 and the offset with it.
    float2 dir = _L2WindDirection.xy;
    float dirLen = length(dir);
    dir = dirLen > 0.0001 ? dir / dirLen : float2(1.0, 0.0);

    // Per-object phase from the pivot so neighbouring trees never swing in lockstep.
    float phase = dot(pivotWS.xz, float2(0.061, 0.037)) * 6.2831853;

    // Rate anchor. The USX authors one number per mesh, `Frequency = 15` on the shipped
    // trees, and the native sway is a slow lean, not a buzz. Read it as cycles per minute:
    // 15/min is one crown sway every 4 s. Treating it as hertz ran the crown at ~15 Hz,
    // which is the "trees vibrate" report, and the earlier 7.36/s anchor was still ~5x
    // too fast. Frequency only scales the rate here, so 20 sways slightly faster than 15.
    float cyclesPerSecond = max(_SwaySpeed, 0.0001) / 60.0;
    float rate = cyclesPerSecond * 6.2831853 * max(_L2WindDirection.w, 0.0001);
    float t = _Time.y * rate + phase;

    // The original is one sine on the actor's sway clock. Extra lobes on top of it
    // multiplied the visible rate and read as a vibration, so keep a single term.
    float sway = sin(t);

    float height = max(positionWS.y - pivotWS.y, 0.0);
    float angle = radians(max(_SwayAmplitude, 0.0) * max(_L2WindDirection.z, 0.0));

    float2 offset = dir * (height * angle * sway);
    positionWS.xz += offset;
    // Tilting by `angle` shortens the vertical leg; keep the crown from stretching upward.
    positionWS.y -= height * angle * angle * 0.5 * (sway * sway);
    return positionWS;
}

#endif
