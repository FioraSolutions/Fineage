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

        Pass
        {
            Name "EnchantAura"
            // OB_Translucent (3) in D3DDrv.dll: Src=D3DBLEND_ONE (2), Dst=D3DBLEND_ONE (2)
            Blend One One
            ZWrite On
            ZTest LEqual
            // LineageWeapons.rangesample hull material is two-sided (_Cull Off on import mat).
            Cull Off
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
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

            // Captured retail path: L2/World/ActorEnvAdd L2_CameraEnvUv (incident = normalize(positionVS)).
            float3 EnchantAuraCameraEnv(float3 positionWS, float3 normalWS)
            {
                float3 p = TransformWorldToView(positionWS);
                float3 n = normalize(TransformWorldToViewDir(normalWS));
                float3 r = reflect(normalize(p), n);
                r.z = -r.z; // Unity view space to D3D view space
                return float3(r.z, r.y, -r.x); // TexRotator fixed pitch -90 (captured D3D path)
            }

            // Shell is unlit (unproven: lighting unproven).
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

            half4 frag(Varyings IN) : SV_Target
            {
                // TCS_CameraEnvMapCoords: per-pixel (low-poly rangesample was faceting at corners).
                float3 env = EnchantAuraCameraEnv(IN.positionWS, normalize(IN.normalWS));
                // FadeColor x cubemap (CO_Multiply), FC_Linear (unproven: 1 vs 2 period unproven)
                float period = max(_FadePeriod, 1e-4);
                float a = 1.0 - abs(2.0 * frac(_Time.y / period) - 1.0);
                half3 fade = lerp(_Color1.rgb, _Color2.rgb, (half)a);
                half3 s = SAMPLE_TEXTURECUBE(_Cube, sampler_Cube, env).rgb * fade;
                s *= _Opacity;
                // Skip depth/color on invisible hull fragments so low Env.int Opacity does not occlude nearby geometry.
                half lum = max(s.r, max(s.g, s.b));
                clip(lum - (half)0.004);
                return half4(saturate(s), 1.0);
            }
            ENDHLSL
        }
    }
}