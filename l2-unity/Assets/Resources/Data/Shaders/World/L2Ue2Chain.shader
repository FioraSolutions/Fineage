// One UE2 world material path. Slots and ops come from L2Ue2MaterialChain:
// Shader diffuse / opacity / specular / self-illumination / detail,
// Combiner, TexEnvMap, and per-slot UV (TexPanner, TexOscillator, TexScaler).
Shader "L2/World/Ue2Chain"
{
    Properties
    {
        [MainTexture] _BaseMap ("Diffuse", 2D) = "white" {}
        _OpacityMap ("Opacity", 2D) = "white" {}
        _SpecularMap ("Specular", 2D) = "black" {}
        _SpecMask ("Specularity Mask", 2D) = "white" {}
        _EmissionMap ("Self Illumination", 2D) = "black" {}
        _EmissionMask ("Self Illumination Mask", 2D) = "white" {}
        _DetailMap ("Detail", 2D) = "white" {}
        _EnvMap ("Env", 2D) = "black" {}
        _CombineMap ("Combiner B", 2D) = "white" {}
        _CombineMask ("Combiner Mask", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _DetailScale ("Detail Scale", Float) = 1
        _CombineOp ("Combine Op", Float) = -1
        _AlphaOp ("Alpha Op", Float) = -1
        _EnvMapType ("Env Type", Float) = -1
        _HasOpacity ("Has Opacity", Float) = 0
        _HasSpec ("Has Specular", Float) = 0
        _HasSpecMask ("Has Spec Mask", Float) = 0
        _HasEmit ("Has Emission", Float) = 0
        _HasEmitMask ("Has Emission Mask", Float) = 0
        _HasDetail ("Has Detail", Float) = 0
        _HasEnv ("Has Env", Float) = 0
        _HasCombine ("Has Combine", Float) = 0
        _HasCombineMask ("Has Combine Mask", Float) = 0
        _CombineMaskVertexColor ("Combiner Mask From Vertex Color", Float) = 0
        _CombineModulateScale ("Combiner Modulate Scale", Float) = 1
        _CombineInvertMask ("Combiner Invert Mask", Float) = 0
        _HasCombineMaterial2Color ("Combiner Material2 Is Color", Float) = 0
        _CombineMaterial2Color ("Combiner Material2 Color", Color) = (1, 1, 1, 1)
        _Modulate2X ("Modulate 2X", Float) = 1
        _ModulateSpecular2X ("Modulate Specular 2X", Float) = 0
        _LightSpecular ("Light Specular", Float) = 0
        _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "L2Modulate2XLighting.hlsl"

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_OpacityMap); SAMPLER(sampler_OpacityMap);
    TEXTURE2D(_SpecularMap); SAMPLER(sampler_SpecularMap);
    TEXTURE2D(_SpecMask); SAMPLER(sampler_SpecMask);
    TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
    TEXTURE2D(_EmissionMask); SAMPLER(sampler_EmissionMask);
    TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
    TEXTURE2D(_EnvMap); SAMPLER(sampler_EnvMap);
    TEXTURE2D(_CombineMap); SAMPLER(sampler_CombineMap);
    TEXTURE2D(_CombineMask); SAMPLER(sampler_CombineMask);

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _OpacityMap_ST;
        float4 _SpecularMap_ST;
        float4 _SpecMask_ST;
        float4 _EmissionMap_ST;
        float4 _EmissionMask_ST;
        float4 _DetailMap_ST;
        float4 _EnvMap_ST;
        float4 _CombineMap_ST;
        float4 _CombineMask_ST;
        float4 _BaseColor;
        float _DetailScale;
        float _CombineOp;
        float _AlphaOp;
        float _EnvMapType;
        float _HasOpacity;
        float _HasSpec;
        float _HasSpecMask;
        float _HasEmit;
        float _HasEmitMask;
        float _HasDetail;
        float _HasEnv;
        float _HasCombine;
        float _HasCombineMask;
        float _CombineMaskVertexColor;
        float _CombineModulateScale;
        float _CombineInvertMask;
        float _HasCombineMaterial2Color;
        float4 _CombineMaterial2Color;
        float _Modulate2X;
        float _ModulateSpecular2X;
        float _LightSpecular;
        float _AlphaClip;
        float _Cutoff;
        float _Cull;
        float _ZWrite;
        float _SrcBlend;
        float _DstBlend;
    CBUFFER_END

    float4 L2_Combine(float4 a, float4 b, float4 mask)
    {
        if (_CombineInvertMask > 0.5)
            mask.a = 1.0 - mask.a;
        float4 c = a;
        if (_CombineOp < 0.5) c = a;
        else if (_CombineOp < 1.5) c = b;
        else if (_CombineOp < 2.5) c = a * b;
        else if (_CombineOp < 3.5) c = a + b;
        else if (_CombineOp < 4.5) c = a - b;
        else if (_CombineOp < 5.5) c = lerp(a, b, mask.a);
        else if (_CombineOp < 6.5) c = a + b * mask.a;
        else c.rgb = mask.rgb;

        // Combiner.uc / Beyond Unreal Combiner: Modulate2X/4X only when CombineOperation is CO_Multiply.
        // D3D modulate2x clamps the doubled product to [0,1] — saturate after multiply.
        if (_CombineOp > 1.5 && _CombineOp < 2.5)
        {
            if (_CombineModulateScale > 3.5)
                c.rgb = saturate(c.rgb * 4.0);
            else if (_CombineModulateScale > 1.5)
                c.rgb = saturate(c.rgb * 2.0);
        }

        float al = c.a;
        if (_AlphaOp < -0.5) al = c.a;
        // AO_Use_Mask without a Mask texture: retail uses Material1 alpha, not an opaque 1.0 mask.
        else if (_AlphaOp < 0.5) al = _HasCombineMask > 0.5 ? mask.a : a.a;
        else if (_AlphaOp < 1.5) al = a.a * b.a;
        else if (_AlphaOp < 2.5) al = saturate(a.a + b.a);
        else if (_AlphaOp < 3.5) al = a.a;
        else al = b.a;
        c.a = al;
        return c;
    }

    // ONE alpha for every pass of this shader. URP draws an alpha-tested chain material in its
    // opaque range against the DepthOnly / DepthNormalsOnly prepass, so forward and both
    // prepass passes must clip on exactly the same alpha (diffuse * BaseColor, Combiner,
    // opacity map), not on a raw texture sample.
    float4 L2_ChainDiffuse(float2 uv, float4 vertexColor)
    {
        float4 diff = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap)) * _BaseColor;
        if (_HasCombine > 0.5)
        {
            float4 b = _HasCombineMaterial2Color > 0.5
                ? _CombineMaterial2Color
                : SAMPLE_TEXTURE2D(_CombineMap, sampler_CombineMap, TRANSFORM_TEX(uv, _CombineMap));
            float4 mask = float4(1, 1, 1, 1);
            if (_HasCombineMask > 0.5)
            {
                if (_CombineMaskVertexColor > 0.5)
                    mask = vertexColor;
                else
                    mask = SAMPLE_TEXTURE2D(_CombineMask, sampler_CombineMask, TRANSFORM_TEX(uv, _CombineMask));
            }
            diff = L2_Combine(diff, b, mask);
        }
        return diff;
    }

    float L2_ChainCutoutAlpha(float4 diff, float2 uv)
    {
        float alpha = diff.a;
        if (_HasOpacity > 0.5)
            alpha = SAMPLE_TEXTURE2D(_OpacityMap, sampler_OpacityMap, TRANSFORM_TEX(uv, _OpacityMap)).a;
        if (_AlphaClip > 0.5)
            clip(alpha - _Cutoff);
        return alpha;
    }

    float2 L2_EnvUv(float3 normalWS, float3 positionWS)
    {
        float3 n = normalize(normalWS);
        float3 view = normalize(GetCameraPositionWS() - positionWS);
        float3 r = reflect(-view, n);
        float2 uv;
        if (_EnvMapType < 0.5)
            uv = r.xy * 0.5 + 0.5;
        else if (_EnvMapType < 1.5)
        {
            float3 rvs = mul((float3x3)UNITY_MATRIX_V, r);
            uv = rvs.xy;
        }
        else
            uv = r.xy * 0.5 + 0.5;
        return uv * _EnvMap_ST.xy + _EnvMap_ST.zw;
    }
    ENDHLSL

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
        ZWrite [_ZWrite]
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "L2Ue2ChainForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 color : COLOR;
                float viewAbsZ : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                float3 vtx = IN.color.rgb;
                if (max(max(vtx.r, vtx.g), vtx.b) < 0.001)
                    vtx = float3(1, 1, 1);
                OUT.color = float4(vtx, IN.color.a);
                OUT.viewAbsZ = abs(pos.positionVS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float4 diff = L2_ChainDiffuse(IN.uv, IN.color);
                if (_HasDetail > 0.5)
                {
                    // TRANSFORM_TEX applies _DetailMap_ST.xy to .xy of its first argument: the scaled UVs must be a
                    // float2 before the macro, otherwise it is a scalar and Metal rejects the swizzle.
                    float2 duv0 = IN.uv * max(_DetailScale, 0.001);
                    float2 duv = TRANSFORM_TEX(duv0, _DetailMap);
                    diff.rgb *= SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, duv).rgb;
                }

                float alpha = L2_ChainCutoutAlpha(diff, IN.uv);
                // Opaque OB_Normal (Opacity=None, no AlphaTest): retail does not use diffuse
                // texture alpha for framebuffer output — Dion_NV *_light walls (di_wall11_win)
                // store lighting in RGB with A=0 on most texels and drew see-through (#2725).
                if (_AlphaClip < 0.5 && _HasOpacity < 0.5 && _SrcBlend == 1 && _DstBlend == 0)
                    alpha = 1.0;

                float3 ambient = L2_OrWhite(_L2StaticMeshAmbient.rgb);
                float3 color0 = saturate(IN.color.rgb * ambient * 0.5);
                float3 rgb = _Modulate2X > 0.5 ? L2_Modulate2X(diff.rgb, color0) : saturate(diff.rgb);

                if (_HasEmit > 0.5)
                {
                    float3 emit = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, TRANSFORM_TEX(IN.uv, _EmissionMap)).rgb;
                    if (_HasEmitMask > 0.5)
                        emit *= SAMPLE_TEXTURE2D(_EmissionMask, sampler_EmissionMask, TRANSFORM_TEX(IN.uv, _EmissionMask)).a;
                    rgb += emit;
                }

                if (_HasSpec > 0.5 || _HasEnv > 0.5)
                {
                    float3 spec = 0;
                    if (_HasEnv > 0.5)
                        spec = SAMPLE_TEXTURE2D(_EnvMap, sampler_EnvMap, L2_EnvUv(IN.normalWS, IN.positionWS)).rgb;
                    else
                        spec = SAMPLE_TEXTURE2D(_SpecularMap, sampler_SpecularMap, TRANSFORM_TEX(IN.uv, _SpecularMap)).rgb;
                    if (_HasSpecMask > 0.5)
                        spec *= SAMPLE_TEXTURE2D(_SpecMask, sampler_SpecMask, TRANSFORM_TEX(IN.uv, _SpecMask)).a;
                    if (_LightSpecular > 0.5)
                        spec *= color0;
                    if (_ModulateSpecular2X > 0.5)
                        spec *= 2.0;
                    rgb += spec;
                }

                // D3D9 fixed-function output is 8-bit UNORM [0, 1] before fog; without saturate,
                // diffuse + SelfIllumination + Specular (e.g. DE Village lanterns DE_V_cube_deco3_c)
                // exceeds 1.0 in URP HDR and blows out to white under bloom/tonemapping.
                bool fogToBlack = (_SrcBlend > 0.5 && _SrcBlend < 1.5)
                    && ((_DstBlend > 0.5 && _DstBlend < 1.5) || (_DstBlend > 5.5 && _DstBlend < 6.5));
                rgb = fogToBlack
                    ? L2_LinearFogBlack(saturate(rgb), IN.viewAbsZ)
                    : L2_LinearFog(saturate(rgb), IN.viewAbsZ);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite [_ZWrite]
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma target 3.0
            #pragma multi_compile_instancing

            struct DepthAttrs
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVaryings DepthVert(DepthAttrs IN)
            {
                DepthVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half DepthFrag(DepthVaryings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                L2_ChainCutoutAlpha(L2_ChainDiffuse(IN.uv, float4(1, 1, 1, 1)), IN.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma target 3.0
            #pragma multi_compile_instancing

            struct DNAttrs
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DNVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DNVaryings DepthNormalsVert(DNAttrs IN)
            {
                DNVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = GetVertexPositionInputs(IN.positionOS.xyz).positionCS;
                OUT.uv = IN.uv;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(DNVaryings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                L2_ChainCutoutAlpha(L2_ChainDiffuse(IN.uv, float4(1, 1, 1, 1)), IN.uv);
                return half4(normalize(IN.normalWS) * 0.5 + 0.5, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
