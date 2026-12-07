// D3D9 FF tree bark / stump (пеньки): BlendEnable=false (Zero/Zero unused).
// rgb = saturate(tex * Color0 * 2), Color0 = vertex * (StaticMeshAmbient>>1).
//
// Sway stays 0 on bark (the original only flags foliage meshes with bSwayObject), but the
// displacement hook lives here too: a bark mesh inside a swaying tree package would
// otherwise render and depth-test at two different places.
Shader "L2/World/TreeModulate2X"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Alpha Cutoff", Float) = 0
        [HideInInspector] _L2HasSunMask ("L2 Sun Mask", Float) = 0
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
        _SwayAmplitude ("Sway Amplitude (deg)", Float) = 0
        _SwaySpeed ("Sway Speed", Float) = 1
        // Declared only to keep the leaf shader's UnityPerMaterial layout; bark is never
        // two-sided and always writes depth.
        [HideInInspector] _L2TreatAsTwoSided ("TreatAsTwoSided", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        ZWrite On
        ZTest LEqual
        Blend Off
        ColorMask RGBA

        Pass
        {
            Name "L2TreeForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0
            #include "L2TreeCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 sunMask : TEXCOORD3;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float viewAbsZ : TEXCOORD1;
                float3 sun : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                positionWS = L2_TreeSwayWorld(positionWS, pivotWS);
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.uv = L2_TreeUv(IN.uv);
                OUT.color = L2_TreeVertexColor(IN.color);
                OUT.sun = L2_StaticMeshDirectSun(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewAbsZ = abs(TransformWorldToView(positionWS).z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                float3 rgb = L2_TreeColorRgb(tex.rgb, IN.color.rgb, IN.sun, IN.viewAbsZ);
                return half4(rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma target 2.0
            #include "L2TreeCommon.hlsl"

            struct DepthAttrs
            {
                float4 positionOS : POSITION;
            };

            float4 DepthVert(DepthAttrs IN) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                positionWS = L2_TreeSwayWorld(positionWS, TransformObjectToWorld(float3(0, 0, 0)));
                return TransformWorldToHClip(positionWS);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma target 2.0
            #include "L2TreeCommon.hlsl"

            struct DNAttrs
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            DNVaryings DepthNormalsVert(DNAttrs IN)
            {
                DNVaryings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                positionWS = L2_TreeSwayWorld(positionWS, TransformObjectToWorld(float3(0, 0, 0)));
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(DNVaryings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                return half4(n * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
