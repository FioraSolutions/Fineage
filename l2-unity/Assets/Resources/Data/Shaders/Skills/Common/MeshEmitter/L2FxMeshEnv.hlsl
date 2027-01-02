#ifndef L2_FX_MESH_ENV_INCLUDED
#define L2_FX_MESH_ENV_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_EnvMap);
TEXTURE2D(_SelfIllumEnvMap);
SAMPLER(sampler_EnvMap);
SAMPLER(sampler_SelfIllumEnvMap);

float2 L2FxMesh_EnvUv(float3 normalWS, float3 positionWS, float4 envMapST, float envMapType)
{
    float3 n = normalize(normalWS);
    float3 view = normalize(GetCameraPositionWS() - positionWS);
    float3 r = reflect(-view, n);
    float2 uv;
    if (envMapType < 0.5)
        uv = r.xy * 0.5 + 0.5;
    else if (envMapType < 1.5)
    {
        float3 rvs = mul((float3x3)UNITY_MATRIX_V, r);
        uv = rvs.xy;
    }
    else
        uv = r.xy * 0.5 + 0.5;
    return uv * envMapST.xy + envMapST.zw;
}

half3 L2FxMesh_ApplyEnv(
    half3 rgb,
    float3 normalWS,
    float3 positionWS,
    float4 envMapST,
    float envMapType,
    float modulateSpecular2X)
{
    half3 env = SAMPLE_TEXTURE2D(_EnvMap, sampler_EnvMap, L2FxMesh_EnvUv(normalWS, positionWS, envMapST, envMapType)).rgb;
    if (modulateSpecular2X > 0.5)
        env *= 2.0h;
    return rgb + env;
}

#endif