using System;

/// <summary>
/// Parses UE2 texture tokens from dumps (<c>l2_skies.FlareSet.Sun01</c>).
/// Storage is always <c>Data/Textures/&lt;rootPackage&gt;/&lt;leafName&gt;</c> (outer groups are not folders).
/// </summary>
public static class L2InterludeTextureReference
{
    /// <summary>Committed Resources folder for original sky sun / lens-flare PNGs.</summary>
    public const string SkyTexturesStoragePackage = "l2_skies";

    public static string ToPackageDotName(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            throw new ArgumentException("texture reference is empty", nameof(reference));
        if (reference.StartsWith("import:", StringComparison.Ordinal))
            throw new ArgumentException(
                "import ref must be resolved at extract time to a qualified_ref (outer import chain); got "
                + reference,
                nameof(reference));
        return reference;
    }

    /// <summary>Root UE package folder + texture object name (last segment).</summary>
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
        if (result.Length < 2)
            throw new ArgumentException("texture reference is not package.name form: " + packageDotName, nameof(packageDotName));
        return new[] { result[0], result[^1] };
    }

    public static string StoragePackageRoot(string reference)
    {
        return PackageFolderAndLeaf(ToPackageDotName(reference))[0];
    }

    public static bool IsSkyTexturesStorageReference(string reference)
    {
        return string.Equals(
            StoragePackageRoot(reference),
            SkyTexturesStoragePackage,
            StringComparison.OrdinalIgnoreCase);
    }
}