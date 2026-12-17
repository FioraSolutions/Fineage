using System;

/// <summary>
/// Parses UE2 texture tokens from dumps (<c>l2_skies.FlareSet.Sun01</c>).
/// Storage is always <c>Data/Textures/&lt;rootPackage&gt;/&lt;leafName&gt;</c> (outer groups are not folders).
/// </summary>
public static class L2InterludeTextureReference
{
    /// <summary>Committed Resources folder for original sky sun / lens-flare PNGs (case-sensitive path).</summary>
    public const string SkyTexturesStoragePackage = "l2_skies";

    /// <summary>NSun0 skin from Lobby import outer chain (LoginVista / runtime).</summary>
    public const string QualifiedNsun0Skin = "l2_skies.FlareSet.Sun01";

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

    /// <summary>Maps UE package names to committed Resources folder names.</summary>
    public static string NormalizeStoragePackageFolder(string packageRoot)
    {
        if (string.Equals(packageRoot, "L2_Skies", StringComparison.Ordinal))
            return SkyTexturesStoragePackage;
        return packageRoot;
    }

    /// <summary>Root UE package folder + texture object name (last segment), storage folder normalized.</summary>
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
        return new[] { NormalizeStoragePackageFolder(result[0]), result[^1] };
    }

    /// <summary>
    /// Qualified multi-segment refs only. Returns false when the token has no <c>.</c> (BSP package names).
    /// Throws on unresolved <c>import:</c> tokens.
    /// </summary>
    public static bool TryParseStorageFolderAndLeaf(string reference, out string storageFolder, out string leaf)
    {
        storageFolder = null;
        leaf = null;
        if (string.IsNullOrEmpty(reference))
            return false;
        if (reference.StartsWith("import:", StringComparison.Ordinal))
            throw new ArgumentException(
                "import ref must be resolved at extract time to qualified_ref; got " + reference,
                nameof(reference));
        if (reference.IndexOf('.') < 0)
            return false;
        string packageDot;
        try
        {
            packageDot = ToPackageDotName(reference);
        }
        catch (ArgumentException)
        {
            return false;
        }
        string[] parts;
        try
        {
            parts = PackageFolderAndLeaf(packageDot);
        }
        catch (ArgumentException)
        {
            return false;
        }
        storageFolder = parts[0];
        leaf = parts[1];
        return true;
    }

    public static string StoragePackageRoot(string reference)
    {
        return PackageFolderAndLeaf(ToPackageDotName(reference))[0];
    }

    public static bool IsSkyTexturesStorageReference(string reference)
    {
        if (!TryParseStorageFolderAndLeaf(reference, out string folder, out _))
            return false;
        return string.Equals(folder, SkyTexturesStoragePackage, StringComparison.Ordinal);
    }
}