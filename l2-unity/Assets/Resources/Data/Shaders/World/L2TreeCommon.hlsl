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
    // Cycles per second at wind speed 1.0.
    float _SwaySpeed;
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

    // UStaticMesh.Frequency is cycles per second at a full gust.
    float hertz = max(_SwaySpeed, 0.0001) * max(_L2WindDirection.w, 0.0001);
    float t = _Time.y * hertz * 6.2831853 + phase;

    // Two out-of-phase lobes: a slow lean plus a smaller secondary wobble.
    float sway = sin(t) * 0.75 + sin(t * 2.17 + 1.3) * 0.25;
    float lean = sin(t * 0.61 + 0.7) * 0.5;

    float height = max(positionWS.y - pivotWS.y, 0.0);
    float angle = radians(max(_SwayAmplitude, 0.0) * max(_L2WindDirection.z, 0.0));

    float2 offset = dir * (height * angle * sway)
                    + float2(-dir.y, dir.x) * (height * angle * lean * 0.45);
    positionWS.xz += offset;
    // Tilting by `angle` shortens the vertical leg; keep the crown from stretching upward.
    positionWS.y -= height * angle * angle * 0.5 * (sway * sway);
    return positionWS;
}

#endif
