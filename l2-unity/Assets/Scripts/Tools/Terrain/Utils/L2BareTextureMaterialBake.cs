#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates committed URP Lit materials for indexed bare UTexture references when the diffuse PNG
/// exists but no <c>.mat</c> has been imported yet (BSP brush bake and static mesh slot bind).
/// </summary>
public static class L2BareTextureMaterialBake
{
    public static Material TryCreateOrLoad(string ueMaterialRef, string matAssetPath, string logContext)
    {
        if (string.IsNullOrEmpty(ueMaterialRef) || string.IsNullOrEmpty(matAssetPath))
            return null;

        Material existing = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
        if (existing != null)
            return existing;

        string shortName = L2Ue2MaterialChain.ShortName(ueMaterialRef);
        if (string.IsNullOrEmpty(shortName)
            || !L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot(shortName))
            return null;

        string texPath = TextureUtils.GetTexturePath(ueMaterialRef);
        if (string.IsNullOrEmpty(texPath))
            return null;
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (diffuse == null)
            return null;

        string matDir = Path.GetDirectoryName(matAssetPath)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(matDir))
            return null;
        EnsureFolderPath(matDir);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("[BareTexture] " + logContext + ": URP Lit shader not found for " + ueMaterialRef);
            return null;
        }

        var mat = new Material(shader) { name = shortName };
        mat.SetTexture("_BaseMap", diffuse);
        mat.SetTexture("_MainTex", diffuse);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Smoothness", 0f);
        mat = L2BakedAssetWriter.WriteInPlace(mat, matAssetPath);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolderPath(string assetsFolder)
    {
        if (AssetDatabase.IsValidFolder(assetsFolder))
            return;
        string parent = Path.GetDirectoryName(assetsFolder)?.Replace('\\', '/');
        string leaf = Path.GetFileName(assetsFolder);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf))
            throw new InvalidDataException("[BareTexture] invalid materials folder " + assetsFolder);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolderPath(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
#endif