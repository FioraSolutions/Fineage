#if (UNITY_EDITOR) 
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TextureUtils
{
    public static Texture LoadTextureFromInfo(string info, int size) {
        Texture texture = AssetDatabase.LoadAssetAtPath<Texture>(GetTexturePath(info));

        return texture;
    }

    const string TextureRoot = "Assets/Resources/Data/Textures";

    /// <summary>
    /// The single resolver for every texture-package asset path: the dump spells the package
    /// (<c>T_oren</c>), the repository folder may spell it differently (<c>t_oren</c>), and
    /// <see cref="L2AssetPathCase"/> picks the real one. A path that is not on disk comes back
    /// as written so the caller can name it in its error; nothing is guessed here.
    /// </summary>
    static string ResolveTextureAsset(string assetPath) {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return L2AssetPathCase.Resolve(projectRoot, assetPath, out _);
    }

    public static string GetTexturePath(string value) {
        if (string.IsNullOrEmpty(value)) {
            return null;
        }
        string[] folderTexture = L2MetaDataUtils.GetFolderAndFileFromInfo(value);
        return ResolveTextureAsset(TextureRoot + "/" + folderTexture[0] + "/" + folderTexture[1] + ".png");
    }

    public static string GetMaterialPath(string value) {
        if (string.IsNullOrEmpty(value)) {
            return null;
        }

        string[] folderTexture = L2MetaDataUtils.GetFolderAndFileFromInfo(value);
        if (folderTexture == null || folderTexture.Length < 2
            || string.IsNullOrEmpty(folderTexture[0]) || string.IsNullOrEmpty(folderTexture[1]))
            return null;
        return ResolveTextureAsset(TextureRoot + "/" + folderTexture[0] + "/Materials/" + folderTexture[1] + ".mat");
    }

    public static string GetHeightMapPath(string value) {
        if (string.IsNullOrEmpty(value)) {
            return null;
        }
        string[] folderTexture = L2MetaDataUtils.GetFolderAndFileFromInfo(value);
        return ResolveTextureAsset(TextureRoot + "/" + folderTexture[0] + "/Height." + folderTexture[1] + ".bmp");
    }
}
#endif
