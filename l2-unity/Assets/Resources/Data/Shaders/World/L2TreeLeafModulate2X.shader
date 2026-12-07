// D3D9 FF tree leaves: Blend SrcAlpha/InvSrcAlpha, AlphaTest GREATER 0.
// rgb = saturate(tex * Color0 * 2); a = tex.a * Color0.a (not *2).
//
// TreatAsTwoSided: UE2 flips the shading normal per backface and lights the far side
// of a leaf quad with the normal that faces the camera. Without it both sides of one
// quad bake to the same brightness and the crown reads as flat cardboard.
//
// ZWrite stays OFF and the queue stays Transparent, exactly as the props dumps ship it:
// every speaking_tree_t leaf material has `ZWrite = false` and `AlphaTest = true`. An
// earlier change (#2010) read the dumps as ZWrite=true, moved the crown to the AlphaTest
// queue and wrote depth there; the fully transparent texels of a quad sit at alpha 0 and
// `clip(a - 0)` keeps them, so they punched opaque rectangles into the depth buffer and
// the crown rendered as square plates with a static shell around it. Do not write depth.
//
// Sway: the original sways the StaticMesh actor (AActor.SwayRotationOrig) when the mesh
// has bSwayObject. One shared wind (L2WorldWind) drives leaves and deco grass together,
// and L2_TreeSwayWorld is the only displacement path, so adding a depth pass later
// cannot desync from the visible crown.
//
// D3D9 render state: SrcAlpha/InvSrcAlpha with AlphaTest in the Transparent queue, and
// TreatAsTwoSided taken from the material (see the header).
Shader "L2/World/TreeLeafModulate2X"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0
        // UE2 TreatAsTwoSided: flip the normal on backfaces so the far side of a leaf
        // quad is lit instead of black. From the props dump (true on every tree package).
        [Toggle] _L2TreatAsTwoSided ("TreatAsTwoSided", Float) = 1
        // UE2 ZWrite of the leaf shader. Every speaking_tree_t leaf dumps ZWrite=false and
        // the render state below stays Transparent; the value is carried so the family keeps
        // one UnityPerMaterial layout, not because anything reads it.
        [HideInInspector] _ZWrite ("ZWrite", Float) = 0
        [HideInInspector] _L2HasSunMask ("L2 Sun Mask", Float) = 0
        [HideInInspector] _MainTex ("BaseMap", 2D) = "white" {}
        _SwayAmplitude ("Sway Amplitude (deg)", Float) = 0
        _SwaySpeed ("Sway Speed", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "UniversalMaterialType" = "Unlit"
            "IgnoreProjector" = "True"
        }

        Cull [_Cull]
        // ZWrite Off / Transparent, straight from the props dumps. The alpha test only
        // discards; it never writes depth, so a crown keeps blending against itself in
        // draw order instead of punching opaque rectangles.
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGBA

        Pass
        {
            Name "L2TreeLeafForwardOnly"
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
                float3 worldNormal : TEXCOORD2;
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
                // The sun term needs the facing-corrected normal, and only the fragment
                // shader knows which side of the quad it is on.
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewAbsZ = abs(TransformWorldToView(positionWS).z);
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                float3 normalWS = IN.worldNormal;
                // UE2 TreatAsTwoSided: light the backface with the normal turned toward the
                // camera, not the one pointing away. Without the flip a leaf quad has one
                // brightness on both sides and the crown collapses to flat cardboard.
                bool isFrontFace = IS_FRONT_VFACE(facing, true, false);
                if (_L2TreatAsTwoSided > 0.5 && !isFrontFace)
                    normalWS = -normalWS;
                float3 sun = L2_StaticMeshDirectSun(normalWS);
                float3 rgb = L2_TreeColorRgb(tex.rgb, IN.color.rgb, sun, IN.viewAbsZ);
                float a = saturate(tex.a * IN.color.a * _BaseColor.a);
                // D3D9 AlphaTest GREATER AlphaRef is strict: alpha equal to the ref is
                // discarded. `clip(a - 0)` keeps the fully transparent texels (a == 0),
                // which is why a crown whose dump says AlphaRef = 0 rendered as opaque
                // square plates. The epsilon makes the comparison strict.
                clip(a - _Cutoff - 1e-5);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
