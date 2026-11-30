// UE2 PF_FakeBackdrop / SkyZone surface. No world lighting or DistanceFog:
// ColorModifier already provides the original material color.
Shader "L2/Sky/BackdropUnlit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Original diffuse texture", 2D) = "white" {}
        _OpacityMap ("Original opacity texture", 2D) = "white" {}
        [Toggle] _UseSeparateOpacity ("Separate opacity", Float) = 0
        [MainColor] _BaseColor ("Original ColorModifier", Color) = (1, 1, 1, 1)
        [Toggle] _Opaque ("Opaque ColorModifier", Float) = 0
        [Toggle] _ForceLod0 ("Solid tint LOD0", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination", Float) = 10
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth write", Float) = 0
        // Equal: with positionCS forced to the far plane, only pixels the world
        // left cleared stay sky. LessEqual on reversed-Z (far=0) would composite
        // HazeRing over lobby_back and wash out Jungle03's canopy rays.
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 3
        _ZBias ("Coplanar sky bias", Float) = -1
        [HideInInspector] _L2SkyOrder ("Original sky layer order", Int) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "L2SkyBackdrop"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Offset [_ZBias], [_ZBias]
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_OpacityMap);
            SAMPLER(sampler_OpacityMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _OpacityMap_ST;
                float4 _BaseColor;
                float _UseSeparateOpacity;
                float _Opaque;
                float _ForceLod0;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
                float _ZTest;
                float _ZBias;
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
                // UE2 draws the SkyZone first and then clears depth. This pass
                // runs after the world, so the shell sits on the far plane and
                // only fills pixels the world left at the cleared depth.
#if UNITY_REVERSED_Z
                output.positionCS.z = 0.0;
#else
                output.positionCS.z = output.positionCS.w;
#endif
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // D3DDrv DefaultTexMipBias=-0.5, with the original mip chain.
                half4 texel;
                if (_ForceLod0 > 0.5h)
                    texel = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uv, 0);
                else
                    texel = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv, -0.5h);
                half4 color = texel * (half4)_BaseColor;
                // UE2 Shader AlphaFromGreyScale=1: the cloud PNG's RGB is
                // white, while its alpha is the luminance of the source.
                // PNGs with luminance already stored as opaque RGB have alpha
                // forced to one by TextureImporter, so recover it from RGB.
                if (texel.a >= 0.999h)
                    color.a = texel.r * _BaseColor.a;
                // HazeRing stores its soft gradient in the Opacity texture.
                if (_UseSeparateOpacity > 0.5h)
                    color.a = SAMPLE_TEXTURE2D_BIAS(_OpacityMap, sampler_OpacityMap, input.uv, -0.5h).a * _BaseColor.a;
                if (_Opaque > 0.5h)
                    color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
