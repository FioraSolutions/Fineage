Shader "L2/Effects/EnchantGlowParticle"
{
    Properties
    {
        _BaseMap ("Wisp Sheet", 2D) = "white" {}
        _Intensity ("HDR Intensity", Float) = 2.4
        _TilesX ("Horizontal Tiles", Float) = 4.0
        _RotateTile90 ("Rotate Tile 90 Deg (1=yes)", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+55" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "EnchantGlowParticle"
            // Soft-additive: adds premultiplied RGB smoothly without blowing out overlapping particles to white,
            // and treats DXT1 black background as completely transparent.
            Blend One OneMinusSrcColor
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Intensity;
                float _TilesX;
                float _RotateTile90;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;

                float2 uv = input.uv;
                if (_RotateTile90 > 0.5 && _TilesX >= 1.0)
                {
                    float tiles = max(1.0, _TilesX);
                    float tileIdx = clamp(floor(uv.x * tiles), 0.0, tiles - 1.0);
                    float localU = clamp(uv.x * tiles - tileIdx, 0.0, 1.0);
                    float localV = uv.y;
                    uv = float2((tileIdx + localV) / tiles, localU);
                }

                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Compensate Linear sRGB darkening on dark DXT1 flame sprites (mean ~27/255) while keeping black = 0.
                half rawLuma = max(tex.r, max(tex.g, tex.b));
                half mask = _RotateTile90 > 0.5 ? pow(saturate(rawLuma), 0.55h) : saturate(tex.a * rawLuma);
                half alpha = saturate(mask * input.color.a);
                half3 rgb = input.color.rgb * alpha * (half)_Intensity;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
