// D3D9 FF water. Blend SrcAlpha/InvSrcAlpha, AlphaTest GREATER 0.
// rgb = saturate(stages * BSPAmbient * 2). a = opacity.a * BSPAmbient.a (not *2).
// ZWrite was not in the capture. Cull defaults off so the sheet is visible from above.
//
// One family, two original chain shapes (both are Engine.u Shader/FinalBlend water):
//
//   _AtlasMode 1 (WaterShader01, FX_E_T.WaterSurfaceShaderSet):
//     Diffuse = Combiner'reflection'(TexOscillator0, com(ocn_s, base1)),
//     ocn_s = ocean-s(ocn_rot(ocean011)) * TexOscillator0(ocean011).
//     Opacity = Texture'base1'
//     _WaterMap = ocean_atlas (20 frames at 9 fps), _DetailMap = base1.
//     Alpha comes from base1 (the Opacity slot). TexOscillator0 runs from the
//     material's _Osc* values (written from its props), ocean-s/ocn_rot from the
//     constants in L2WaterCommon.hlsl (no props file exists for them).
//
//   _AtlasMode 0 (ssq_water_01sh, WaterShaderPan01, elf_water_01sh, z_water01...):
//     Diffuse = the TexPanner/TexOscillator sheet itself.
//     Opacity = that sheet or a separate mask.
//     The pan/oscillator parameters below are written from the props dump by
//     L2WaterMaterial, in exactly the same units as L2Ue2MaterialChain.SampleUv.
//
// Mesh UVs (WaterVolume surfaces) are the brush projection divided by the
// material's UE2 U/V size (L2BrushTexCoords): one ocean tile per 256 UU.
Shader "L2/World/WaterModulate2X"
{
    Properties
    {
        [MainTexture] _WaterMap ("Water sheet / ocean atlas", 2D) = "white" {}
        _DetailMap ("base1 / opacity mask", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0
        [Toggle] _AtlasMode ("20-frame ocean atlas", Float) = 1
        [Toggle] _UvFromMesh ("Uv from mesh (brush projection)", Float) = 0
        [Toggle] _AlphaFromDetail ("Alpha from _DetailMap", Float) = 1
        _ScaleU ("Uv scale U", Float) = 1
        _ScaleV ("Uv scale V", Float) = 1
        _OffsetU ("Uv offset U", Float) = 0
        _OffsetV ("Uv offset V", Float) = 0
        _PanU ("Uv pan U (tiles/s)", Float) = 0
        _PanV ("Uv pan V (tiles/s)", Float) = 0
        [Toggle] _Oscillate ("Uv oscillator", Float) = 0
        _OscUType ("Oscillator U type", Float) = 0
        _OscVType ("Oscillator V type", Float) = 0
        _OscURate ("Oscillator U rate", Float) = 1
        _OscVRate ("Oscillator V rate", Float) = 1
        _OscUPhase ("Oscillator U phase", Float) = 0
        _OscVPhase ("Oscillator V phase", Float) = 0
        _OscUAmp ("Oscillator U amplitude", Float) = 0.1
        _OscVAmp ("Oscillator V amplitude", Float) = 0.1
        _OscUOffset ("Oscillator U base offset", Float) = 0
        _OscVOffset ("Oscillator V base offset", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGBA

        Pass
        {
            Name "L2WaterForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "L2WaterCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float viewAbsZ : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                // WaterVolume quads carry the brush poly's TextureU/TextureV
                // projection, the same projection BSP brushes use. The Ertheia
                // sheet has no such projection (UV 0-1 over 1000 UU) and keeps
                // the world-space sheet UV it was built with.
                float2 uv = _UvFromMesh > 0.5
                    ? IN.uv * _WaterMap_ST.xy + _WaterMap_ST.zw
                    : L2_WaterSheetUv(posInputs.positionWS) * _WaterMap_ST.xy + _WaterMap_ST.zw;
                OUT.uv = uv;
                OUT.viewAbsZ = abs(posInputs.positionVS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float time = _Time.y;
                half4 water = L2_WaterSample(IN.uv, time);
                clip(water.a - (half)_Cutoff - 1e-5);
                float3 rgb = L2_LinearFog(water.rgb, IN.viewAbsZ);
                return half4(rgb, water.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
