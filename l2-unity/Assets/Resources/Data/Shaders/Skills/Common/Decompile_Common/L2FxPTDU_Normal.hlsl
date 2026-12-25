#ifndef L2_FX_PTDU_NORMAL_INCLUDED
#define L2_FX_PTDU_NORMAL_INCLUDED

// USpriteEmitter::FillVertexBuffer — UseDirectionAs=PTDU_Normal (runtime value 2).
// Quad lies in the plane perpendicular to the particle Normal.
// _SurfaceNormals is Unity object space (UE (x,y,z) → Unity (x,z,y)).
// Default Normal is UE local (0,0,1) → Unity local (0,1,0).
// PTRS_Actor is the owner GameObject TRS (GetObjectToWorldMatrix), same as mesh.

float3 L2FxPTDU_Normal_ResolveWS(float3 surfaceNormalMaterial)
{
    float3 localNormal = dot(surfaceNormalMaterial, surfaceNormalMaterial) > 1e-6
        ? surfaceNormalMaterial
        : float3(0.0, 1.0, 0.0);
    float3 normalWS = mul((float3x3)GetObjectToWorldMatrix(), localNormal);
    return dot(normalWS, normalWS) > 1e-6 ? normalize(normalWS) : float3(0.0, 1.0, 0.0);
}

float3 L2FxPTDU_Normal_PositionWS(
    float3 centerWS,
    float2 quadXY,
    float sizeXM,
    float sizeYM,
    float3 surfaceNormalMaterial,
    float spinRadians)
{
    float3 normalWS = L2FxPTDU_Normal_ResolveWS(surfaceNormalMaterial);
    float3 refAxis = abs(normalWS.y) > 0.99 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
    float3 tangent = normalize(cross(refAxis, normalWS));
    float3 bitangent = cross(normalWS, tangent);
    // Sprite spin around the particle Normal. Same sign convention as the
    // billboard path (L2Fx_SpriteSpin_RotateBillboardOffset uses sincos(-angle)):
    // the quad offset is rotated by -spinRadians inside the tangent/bitangent
    // plane, which equals rotating the basis below. spinRadians == 0 leaves
    // cosine = 1, sine = 0, so the basis is unchanged.
    float spinSine;
    float spinCosine;
    sincos(-spinRadians, spinSine, spinCosine);
    float3 spunTangent = tangent * spinCosine + bitangent * spinSine;
    float3 spunBitangent = bitangent * spinCosine - tangent * spinSine;
    return centerWS
        + spunTangent * (quadXY.x * sizeXM)
        + spunBitangent * (quadXY.y * sizeYM);
}

// Callers without sprite spin (Essence projection normal) keep the unspun quad.
float3 L2FxPTDU_Normal_PositionWS(
    float3 centerWS,
    float2 quadXY,
    float sizeXM,
    float sizeYM,
    float3 surfaceNormalMaterial)
{
    return L2FxPTDU_Normal_PositionWS(
        centerWS, quadXY, sizeXM, sizeYM, surfaceNormalMaterial, 0.0);
}

#endif
