Shader "Hidden/L2TerrainSplatUvProbe"
{
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Resources/Data/Shaders/World/L2TerrainSplatUvLaw.hlsl"

            float2 _ProbeMeshUv;
            float4 _ProbeSplatGrid;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            // Graphics.Blit supplies POSITION-only fullscreen verts; SV_VertexID proc draws do not run here.
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 maskUv = L2_TerrainSplatUv(_ProbeMeshUv, _ProbeSplatGrid);
                return float4(maskUv, 0.0, 1.0);
            }
            ENDCG
        }
    }
}