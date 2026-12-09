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
    // UE2 TreatAsTwoSided / ZWrite / OutputBlending live in the leaf material props. Declared here so the
    // bark and leaf shaders keep one UnityPerMaterial layout (a mismatch breaks the SRP
    // batcher); bark simply never flips its normal.
    float _L2TreatAsTwoSided;
    float _ZWrite;
    float _SrcBlend;
    float _DstBlend;
CBUFFER_END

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

// ---- Leaf cutout: ONE definition shared by every pass of L2/World/TreeLeafModulate2X ----
// URP draws the alpha-tested leaf (queue 2450) in its opaque range. With depth priming or
// SSAO/decals that range is tested against the DepthOnly / DepthNormalsOnly prepass, so a
// leaf pass-set without those prepass passes loses every crown pixel (the bald trees).
// The forward, DepthOnly and DepthNormalsOnly passes therefore compute the SAME alpha with
// the SAME clip, and project vertices through the SAME function, from here.
float4 L2_TreeClipPos(float3 positionWS)
{
    return TransformWorldToHClip(positionWS);
}

// D3D9 AlphaFunc GREATER AlphaRef: texels with alpha <= _Cutoff are discarded. The epsilon
// keeps `a == _Cutoff` out, which `clip(a - _Cutoff)` would let through.
// vertexAlpha is L2_TreeVertexColor(...).a.
float L2_TreeLeafCutoutAlpha(half texAlpha, float vertexAlpha)
{
    float a = saturate(texAlpha * vertexAlpha * _BaseColor.a);
    clip(a - _Cutoff - 1e-5);
    return a;
}

// UE2 TreatAsTwoSided: light (and depth-normal) the backface with the normal turned toward
// the camera. Lighting flag only, cull comes from _Cull.
float3 L2_TreeLeafFacingNormal(float3 normalWS, bool isFrontFace)
{
    return (_L2TreatAsTwoSided > 0.5 && !isFrontFace) ? -normalWS : normalWS;
}

#endif
