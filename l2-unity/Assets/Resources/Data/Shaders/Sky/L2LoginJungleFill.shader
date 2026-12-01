// Fullscreen Jungle03 fill for login Camera25 (AfterRendering).
// Paints only above the projected lobby_back top (official card is short for
// 16:9). HazeRing is skipped on login so this band keeps the canopy/rays.
Shader "Hidden/L2/LoginJungleFill"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _UvScale ("UV Scale", Vector) = (1, 1, 0, 0)
        _UvOffset ("UV Offset", Vector) = (0, 0, 0, 0)
        _CardTopV ("Lobby_back viewport top (0=bottom)", Float) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Overlay"
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LoginJungleFill"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _Tint;
            float4 _UvScale;
            float4 _UvOffset;
            float _CardTopV;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                float2 uv = GetFullScreenTriangleTexCoord(input.vertexID);
                output.uv = uv * _UvScale.xy + _UvOffset.xy;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 screenUv = GetNormalizedScreenSpaceUV(input.positionCS);
                // Fullscreen triangle UVs start at the top on D3D/Metal
                // (UNITY_UV_STARTS_AT_TOP). _CardTopV is viewport y from the
                // bottom (lobby_back top ≈ 0.82). Keep the strip above the card.
                float fromTop = 1.0 - _CardTopV;
                if (screenUv.y > fromTop)
                    discard;
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return float4(c.rgb * _Tint.rgb, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
