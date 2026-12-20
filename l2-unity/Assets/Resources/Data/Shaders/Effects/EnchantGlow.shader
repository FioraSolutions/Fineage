// Interlude weapon enchant glow: LineageWeapons.rangesample + weapongrp offset/scale + scrolling aura texture.
Shader "L2/Effects/EnchantGlow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Glow", 2D) = "white" {}
        [HDR] _BaseColor ("Tint", Color) = (0.35, 0.55, 1, 0.6)
        _Intensity ("Intensity", Float) = 1
        _Scroll ("Scroll XY (V along blade)", Vector) = (0, 1.25, 0, 0)
        _EdgeFade ("Length edge fade", Range(0.02, 0.35)) = 0.12
        _SoftAlpha ("Alpha scale", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha One

        Pass
        {
            Name "EnchantGlow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Intensity;
                float4 _Scroll;
                float _EdgeFade;
                float _SoftAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw + _Scroll.xy * _Time.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half luma = max(tex.a, max(tex.r, max(tex.g, tex.b)));

                float fade = _EdgeFade;
                float along = input.uv.x;
                half edge = smoothstep(0, fade, along) * smoothstep(1, 1 - fade, along);

                half3 rgb = tex.rgb * _BaseColor.rgb * _Intensity;
                rgb += luma * _BaseColor.rgb * _Intensity * 0.35h;
                half alpha = saturate(luma * _BaseColor.a * _SoftAlpha * edge);
                return half4(rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}