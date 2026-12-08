using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// The one UE2 brush/BSP texture projection. Every builder that turns an
/// original FPoly (Base, TextureU, TextureV) into mesh UVs goes through here:
/// BSP brushes (L2BrushBuilder), the sky dome (L2BrushBuilder.Sky) and the
/// WaterVolume surfaces (L2InterludeWaterVolumes).
///
/// UE2 (FBspVertexStream / FPoly): texel U = (P - Base) . TextureU,
/// texel V = (P - Base) . TextureV, and the sampled coordinate is the texel
/// coordinate divided by the material's MaterialUSize/MaterialVSize, i.e. the
/// USize/VSize of the texture at the end of its Shader/Combiner/TexModifier
/// chain. P and Base are taken in the same (brush-local) space, which is what
/// UE2 gets after FPoly::Transform moves Base/TextureU/TextureV with the brush.
///
/// Water (2026-12-08): the water builder skipped the division, so every water mesh carried
/// one UV unit per Unreal unit (values up to ~250000). The 256-texel ocean
/// tile repeated every 2 cm, the GPU sampled its smallest mip, and the sea drew
/// as one flat colour on which the 20-frame flipbook and the oscillators could
/// not be seen.
/// </summary>
public static class L2BrushTexCoords
{
    /// <summary>UE2 (u, v) in material tiles, before the Unity V flip.</summary>
    public static Vector2 ProjectUe(Vector3 localPoint, Vector3 polyBase, Vector3 textureU, Vector3 textureV,
        float materialUSize, float materialVSize)
    {
        if (materialUSize <= 0f || materialVSize <= 0f)
            throw new System.ArgumentException("[BrushUv] material U/V size must be positive, got "
                                               + materialUSize + "x" + materialVSize);
        Vector3 d = localPoint - polyBase;
        return new Vector2(Vector3.Dot(d, textureU) / materialUSize, Vector3.Dot(d, textureV) / materialVSize);
    }

    /// <summary>
    /// Unity UV for a repeat-wrapped texture: the PNG's top row is UE2 v = 0 and
    /// Unity v = 1, so v is negated (equal to 1 - v modulo the tile).
    /// </summary>
    public static Vector2 ToUnity(Vector2 ue)
    {
        return new Vector2(ue.x, -ue.y);
    }

    public static Vector2 Project(Vector3 localPoint, Vector3 polyBase, Vector3 textureU, Vector3 textureV,
        float materialUSize, float materialVSize)
    {
        return ToUnity(ProjectUe(localPoint, polyBase, textureU, textureV, materialUSize, materialVSize));
    }

#if UNITY_EDITOR
    /// <summary>
    /// UE2 USize/VSize of an imported original texture: the committed PNG is
    /// mip 0 of the .utx texture (tools/interlude/ExportNamedTextures.java), so
    /// its source dimensions are the original sizes. Unity's Texture.width is
    /// the import size after maxTextureSize and is not used.
    /// </summary>
    public static bool TrySourceSize(Texture texture, out int width, out int height, out string error)
    {
        width = height = 0;
        error = null;
        if (texture == null)
        {
            error = "texture is null";
            return false;
        }
        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path))
        {
            error = "texture " + texture.name + " is not an asset";
            return false;
        }
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
        {
            error = "texture " + path + " has no TextureImporter";
            return false;
        }
        importer.GetSourceTextureWidthAndHeight(out width, out height);
        if (width <= 0 || height <= 0)
        {
            error = "texture " + path + " reports source size " + width + "x" + height;
            return false;
        }
        return true;
    }
#endif
}
