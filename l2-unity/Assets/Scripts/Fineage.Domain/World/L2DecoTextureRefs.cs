using System;

/// <summary>
/// Resolves Interlude <c>Texture'Package.Name'</c> refs to shipped PNG asset paths under
/// <c>Assets/Resources/Data/Textures</c>. Engine-free twin of editor <c>TextureUtils.GetTexturePath</c>.
/// </summary>
public static class L2DecoTextureRefs
{
    public const string TextureRoot = "Assets/Resources/Data/Textures";

    public static string ToPngAssetPath(string textureRef)
    {
        if (string.IsNullOrEmpty(textureRef))
            return null;
        string[] folderFile = SplitPackageRef(textureRef);
        if (folderFile == null || folderFile.Length < 2
            || string.IsNullOrEmpty(folderFile[0]) || string.IsNullOrEmpty(folderFile[1]))
            return null;
        return TextureRoot + "/" + folderFile[0] + "/" + folderFile[1] + ".png";
    }

    /// <summary>Same splitting rule as <c>L2MetaDataUtils.GetFolderAndFileFromInfo</c>.</summary>
    public static string[] SplitPackageRef(string value)
    {
        if (string.IsNullOrEmpty(value))
            return null;
        string textureName = value.Contains("=") ? value.Split('=')[1] : value;
        textureName = textureName.Replace("Texture'", string.Empty);
        textureName = textureName.Replace("StaticMesh'", string.Empty);
        textureName = textureName.Replace("'", string.Empty);
        string[] result = textureName.Split('.');
        if (result.Length == 2)
            return result;
        if (result.Length > 2)
            return new[] { result[0], result[2] };
        return result;
    }
}