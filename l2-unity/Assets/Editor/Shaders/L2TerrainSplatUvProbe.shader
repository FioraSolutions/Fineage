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

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert(uint id : SV_VertexID)
            {
                v2f o;
                float2 uv = float2((id << 1) & 2, id & 2);
                o.pos = float4(uv * 2.0 - 1.0, 0.0, 1.0);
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