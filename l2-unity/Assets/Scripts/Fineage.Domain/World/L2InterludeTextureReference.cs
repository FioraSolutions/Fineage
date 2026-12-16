using System;

/// <summary>
/// Maps an original UE2 texture token (<c>Engine.Flare01</c>, <c>import:Engine:Texture:Sun01</c>)
/// to <c>Data/Textures/&lt;package&gt;/&lt;leaf&gt;</c>. Same split rule as
/// <c>L2MetaDataUtils.GetFolderAndFileFromInfo</c> and <c>TextureUtils.GetTexturePath</c>.
/// </summary>
public static class L2InterludeTextureReference
{
    public static string ToPackageDotName(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            throw new ArgumentException("texture reference is empty", nameof(reference));
        if (reference.StartsWith("import:", StringComparison.Ordinal))
        {
            string[] parts = reference.Split(':');
            if (parts.Length != 4 || !string.Equals(parts[2], "Texture", StringComparison.Ordinal))
                throw new ArgumentException("unsupported import texture reference " + reference, nameof(reference));
            return parts[1] + "." + parts[3];
        }
        return reference;
    }

    public static string ResourcesDataPath(string reference)
    {
        string packageDot = ToPackageDotName(reference);
        string[] folderFile = PackageFolderAndLeaf(packageDot);
        return "Data/Textures/" + folderFile[0] + "/" + folderFile[1];
    }

    public static string[] PackageFolderAndLeaf(string packageDotName)
    {
        if (string.IsNullOrEmpty(packageDotName))
            throw new ArgumentException("texture reference is empty", nameof(packageDotName));
        string name = packageDotName.Contains("=")
            ? packageDotName.Split('=')[1]
            : packageDotName;
        name = name.Replace("Texture'", string.Empty);
        name = name.Replace("StaticMesh'", string.Empty);
        name = name.Replace("'", string.Empty);
        string[] result = name.Split('.');
        if (result.Length == 2)
            return result;
        if (result.Length > 2)
            return new[] { result[0], result[2] };
        throw new ArgumentException("texture reference is not package.name form: " + packageDotName, nameof(packageDotName));
    }
}