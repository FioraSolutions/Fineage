Shader "L2/Effects/EnchantAura"
{
    Properties
    {
        _Cube ("Cubemap", Cube) = "" {}
        _Color1 ("Fade Color 1", Color) = (0.117647, 0.117647, 0.156863, 1)
        _Color2 ("Fade Color 2", Color) = (0.078431, 0.078431, 0.117647, 1)
        _FadePeriod ("Fade Period", Float) = 1.0
        _Opacity ("Env.int Opacity", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+1"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        // Depth from visible aura only: do not write hull depth where Env.int Opacity would not show glow.
        Pass
        {
            Name "EnchantAuraDepth"
            Blend One One
            ZWrite On
            ZTest LEqual
            Cull Off
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_Cube);
            SAMPLER(sampler_Cube);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color1;
                half4 _Color2;
                float _FadePeriod;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            float3 EnchantAuraCameraEnv(float3 positionWS, float3 normalWS)
            {
                float3 p = TransformWorldToView(positionWS);
                float3 n = normalize(TransformWorldToViewDir(normalWS));
                float3 r = reflect(normalize(p), n);
                r.z = -r.z;
                return float3(r.z, r.y, -r.x);
            }

            half3 SampleEnchantAuraRgb(Varyings IN)
            {
                float3 env = EnchantAuraCameraEnv(IN.positionWS, normalize(IN.normalWS));
                float period = max(_FadePeriod, 1e-4);
                float a = 1.0 - abs(2.0 * frac(_Time.y / period) - 1.0);
                half3 fade = lerp(_Color1.rgb, _Color2.rgb, (half)a);
                return SAMPLE_TEXTURECUBE(_Cube, sampler_Cube, env).rgb * fade;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                return OUT;
            }

            half4 fragDepth(Varyings IN) : SV_Target
            {
                half3 rgb = saturate(SampleEnchantAuraRgb(IN)) * _Opacity;
                half lum = max(rgb.r, max(rgb.g, rgb.b));
                clip(lum - (half)0.004);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "EnchantAura"
            // OB_Translucent (3) in D3DDrv.dll: Src=D3DBLEND_ONE (2), Dst=D3DBLEND_ONE (2)
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragColor
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_Cube);
            SAMPLER(sampler_Cube);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color1;
                half4 _Color2;
                float _FadePeriod;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fogCoord   : TEXCOORD2;
            };

            float3 EnchantAuraCameraEnv(float3 positionWS, float3 normalWS)
            {
                float3 p = TransformWorldToView(positionWS);
                float3 n = normalize(TransformWorldToViewDir(normalWS));
                float3 r = reflect(normalize(p), n);
                r.z = -r.z;
                return float3(r.z, r.y, -r.x);
            }

            half3 SampleEnchantAuraRgb(Varyings IN)
            {
                float3 env = EnchantAuraCameraEnv(IN.positionWS, normalize(IN.normalWS));
                float period = max(_FadePeriod, 1e-4);
                float a = 1.0 - abs(2.0 * frac(_Time.y / period) - 1.0);
                half3 fade = lerp(_Color1.rgb, _Color2.rgb, (half)a);
                return SAMPLE_TEXTURECUBE(_Cube, sampler_Cube, env).rgb * fade;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 fragColor(Varyings IN) : SV_Target
            {
                half3 s = saturate(SampleEnchantAuraRgb(IN) * _Opacity);
                return half4(s, 1.0);
            }
            ENDHLSL
        }
    }
}