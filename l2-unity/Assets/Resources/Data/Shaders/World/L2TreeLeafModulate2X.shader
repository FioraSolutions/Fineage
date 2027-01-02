// D3D9 FF tree leaves: blend state, ZWrite, cull and AlphaRef all come from the material's
// UE2 props (Shader.OutputBlending / ZWrite / TwoSided / AlphaRef). AlphaTest is GREATER.
// rgb = saturate(tex * Color0 * 2); a = tex.a * Color0.a (not *2).
//
// TreatAsTwoSided: UE2 flips the shading normal per backface and lights the far side
// of a leaf quad with the normal that faces the camera. Without it both sides of one
// quad bake to the same brightness and the crown reads as flat cardboard. It is a LIGHTING
// flag: cull comes only from Shader.TwoSided via _Cull. ZWrite, blend and the alpha test
// come from the material's props (Shader.Opacity + AlphaTest maps to SrcAlpha/InvSrcAlpha in
// L2Ue2MaterialChain.ApplyBlend); nothing here hardcodes either state.
//
// Passes: forward, DepthOnly and DepthNormalsOnly all take the alpha from the one shared
// L2_TreeLeafCutoutAlpha (same UV, vertex colour, clip). A leaf material that lands in the
// opaque range (queue <= 2500) would otherwise write no depth and fail the colour pass'
// ZTest Equal under URP depth priming, so the crown vanished (bald trees, 2026-12-08).
//
// Sway is not in this shader: FWind::Sway turns the whole StaticMesh actor around its
// pivot (L2StaticMeshSwaySystem), bark and leaves together, when the mesh has bSwayObject.
//
// D3D9 render state: Blend [_SrcBlend] [_DstBlend] and ZWrite [_ZWrite], both written by
// L2Ue2MaterialApply from the evaluated props.
Shader "L2/World/TreeLeafModulate2X"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        // D3D9 AlphaFunc GREATER AlphaRef / 255: texels with alpha <= _Cutoff are discarded.
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0
        // UE2 TreatAsTwoSided: flip the normal on backfaces so the far side of a leaf
        // quad is lit instead of black. From the props dump (true on every tree package).
        [Toggle] _L2TreatAsTwoSided ("TreatAsTwoSided", Float) = 1
        // UE2 ZWrite / AlphaTest of the leaf shader, serialized per material from the
        // props dump; the family ships ZWrite=true + AlphaTest=true.
        [Toggle] _ZWrite ("ZWrite", Float) = 1
        // Shader.OutputBlending as D3D9 factors (OB_Normal = One/Zero, OB_Translucent =
        // SrcAlpha/OneMinusSrcAlpha, ...). Written by L2Ue2MaterialApply.
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [HideInInspector] _L2HasSunMask ("L2 Sun Mask", Float) = 0
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
        // Retail Frequency from ue2-staticmesh-sway.tsv (serialized on .mat for CI; sway is actor-level).
        [HideInInspector] _SwaySpeed ("Retail Frequency", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        // Render state straight from the original props; see the header.
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]
        ColorMask RGBA

        Pass
        {
            Name "L2TreeLeafForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #include "L2TreeCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 sunMask : TEXCOORD3;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float viewAbsZ : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = L2_TreeClipPos(positionWS);
                OUT.uv = L2_TreeUv(IN.uv);
                OUT.color = L2_TreeVertexColor(IN.color);
                // The sun term needs the facing-corrected normal, and only the fragment
                // shader knows which side of the quad it is on.
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewAbsZ = abs(TransformWorldToView(positionWS).z);
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                // Same alpha + clip as the DepthOnly / DepthNormalsOnly passes.
                float a = L2_TreeLeafCutoutAlpha(tex.a, IN.color.a);
                float3 normalWS = L2_TreeLeafFacingNormal(
                    IN.worldNormal, IS_FRONT_VFACE(facing, true, false));
                float3 sun = L2_StaticMeshDirectSun(normalWS);
                float3 rgb = L2_TreeColorRgb(tex.rgb, IN.color.rgb, sun, IN.viewAbsZ);
                return half4(rgb, a);
            }
            ENDHLSL
        }

        // The prepass pair. Without them URP's opaque range (queue <= 2500) has no depth /
        // normals for the leaf and every crown pixel fails the depth test. Alpha, clip,
        // UV, vertex colour and projection come from L2TreeCommon.hlsl, same as forward.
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
            #pragma multi_compile_instancing
            #include "L2TreeCommon.hlsl"

            struct DepthAttrs
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float vertexAlpha : TEXCOORD1;
            };

            DepthVaryings DepthVert(DepthAttrs IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = L2_TreeClipPos(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.uv = L2_TreeUv(IN.uv);
                OUT.vertexAlpha = L2_TreeVertexColor(IN.color).a;
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                half texAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                L2_TreeLeafCutoutAlpha(texAlpha, IN.vertexAlpha);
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
            #pragma multi_compile_instancing
            #include "L2TreeCommon.hlsl"

            struct DNAttrs
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float vertexAlpha : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            DNVaryings DepthNormalsVert(DNAttrs IN)
            {
                DNVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = L2_TreeClipPos(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.uv = L2_TreeUv(IN.uv);
                OUT.vertexAlpha = L2_TreeVertexColor(IN.color).a;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(DNVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half texAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                L2_TreeLeafCutoutAlpha(texAlpha, IN.vertexAlpha);
                float3 n = normalize(L2_TreeLeafFacingNormal(
                    IN.normalWS, IS_FRONT_VFACE(facing, true, false)));
                return half4(n * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
