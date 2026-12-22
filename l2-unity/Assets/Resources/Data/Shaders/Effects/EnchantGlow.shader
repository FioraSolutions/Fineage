Shader "L2/Effects/EnchantGlow"
{
    Properties
    {
        _BaseMap ("Glow Map", 2D) = "white" {}
        [HDR] _BaseColor ("Color A", Color) = (0.16, 0.34, 0.50, 1)
        [HDR] _ColorB ("Color B", Color) = (0.12, 0.27, 0.43, 1)
        _Intensity ("Intensity", Float) = 1.8
        _Opacity ("Opacity", Range(0, 1)) = 0.7
        _CorePower ("Core Falloff", Float) = 2.2
        _PulseSpeed ("Pulse Speed", Float) = 2.2
        _Scroll ("Flow Speed (X,Y,Rot)", Vector) = (4.8, 3.2, 0.95, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "EnchantGlow"
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ColorB;
                float _Intensity;
                float _Opacity;
                float _CorePower;
                float _PulseSpeed;
                float4 _Scroll;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 localDir : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.localDir = normalize(input.positionOS.xyz + float3(1e-5, 0, 0));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndv = saturate(abs(dot(N, V)));

                // Soft volumetric core falloff: sleek aura hugging the weapon, alpha smoothly 0 at silhouette.
                half coreFalloff = pow(ndv, (half)_CorePower);

                // Rotating EnvMap + flowing wispy energy filaments along the weapon axis
                // (emulates UE2 Enchant_Aura001_Shader01 + animated energy wisps).
                float3 nVS = TransformWorldToViewDir(N, true);
                float angle = _Time.y * _Scroll.z;
                float s, c;
                sincos(angle, s, c);
                float2 rotN = float2(nVS.x * c - nVS.y * s, nVS.x * s + nVS.y * c);

                float t = _Time.y;
                float swirl = sin(input.localDir.x * 7.5 - t * _Scroll.x + rotN.y * 4.0);
                float ribbonA = 1.0 - abs(sin(input.localDir.y * 6.5 + input.localDir.z * 5.0 - t * _Scroll.y + swirl * 1.1));
                float ribbonB = 1.0 - abs(sin(input.localDir.x * 11.0 - t * (_Scroll.x * 1.35) + rotN.x * 5.0));
                float wispVeins = pow(saturate(ribbonA * 0.65 + ribbonB * 0.35), 2.4);
                float envBand = 0.5 + 0.5 * sin(rotN.x * 4.5 + rotN.y * 3.8 - t * 1.4);

                half waveWeight = lerp(0.18h, 1.0h, saturate(((half)_Opacity - 0.10h) / 0.90h));
                half shimmer = saturate((half)(0.58 + (0.28 * envBand + 0.48 * wispVeins - 0.16) * (float)waveWeight));

                // Retail Env.int two-color pulsation (R1,G1,B1 <-> R2,G2,B2).
                half pulse = 0.5h + 0.5h * sin((half)t * (half)_PulseSpeed);
                half3 tint = lerp(_BaseColor.rgb, _ColorB.rgb, pulse);

                // Mesh aura visibility stays clearly readable at +4..+6 (where Env.int Opacity=0.10 only gates particles),
                // and intensifies smoothly as Opacity climbs toward 1.0 at +13..+20.
                half meshVis = lerp(0.54h, 0.90h, saturate((half)_Opacity));
                half alpha = saturate(coreFalloff * meshVis * (0.55h + 0.45h * shimmer));
                half3 rgb = tint * (half)_Intensity * (0.72h + 0.65h * shimmer);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
