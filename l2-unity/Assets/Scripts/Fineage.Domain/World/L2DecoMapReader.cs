using System;
using System.IO;

/// <summary>
/// Single reader/packer for DecoLayer DensityMap and ScaleMap masks. Interlude exports store weight
/// in grayscale RGB while alpha is often fully opaque; reading <c>.a</c> bakes solid density everywhere.
/// Top-down row 0 matches <c>L2TerrainCommon.hlsl</c> / ImageSharp decode (no extra <c>flipY</c>).
/// </summary>
public static class L2DecoMapReader
{
    public const int MaxGrayscaleChannelSpread = 8;

    /// <summary>
    /// Validates near-grayscale RGB (allows DXT channel drift) and returns <c>R</c> or average luminance.
    /// Never uses <c>.a</c>.
    /// </summary>
    public static byte GrayscaleMaskSample(byte r, byte g, byte b, byte a, string context)
    {
        int rg = Math.Abs(r - g);
        int gb = Math.Abs(g - b);
        int rb = Math.Abs(r - b);
        int spread = Math.Max(rg, Math.Max(gb, rb));
        if (spread > MaxGrayscaleChannelSpread)
        {
            throw new InvalidDataException(
                "[Interlude deco] " + context + ": DensityMap/ScaleMap must be grayscale (max channel spread <= "
                + MaxGrayscaleChannelSpread + "), got r=" + r + " g=" + g + " b=" + b + " a=" + a);
        }

        return (byte)((r + g + b) / 3);
    }

    public static byte[] PackTopDownGrayscaleMask(
        int width, int height, byte[] rgbaTopDown, int rgbaOffset, string context)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (rgbaTopDown == null)
            throw new ArgumentNullException(nameof(rgbaTopDown));
        int need = rgbaOffset + width * height * 4;
        if (rgbaTopDown.Length < need)
            throw new InvalidDataException("[Interlude deco] " + context + ": RGBA buffer too short");

        var mask = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int o = rgbaOffset + (y * width + x) * 4;
                mask[y * width + x] = GrayscaleMaskSample(
                    rgbaTopDown[o], rgbaTopDown[o + 1], rgbaTopDown[o + 2], rgbaTopDown[o + 3], context);
            }
        }

        return mask;
    }

    /// <summary>
    /// Packs Unity <c>GetPixels32</c> (row 0 = bottom) into top-down archive orientation.
    /// </summary>
    public static byte[] FlipPackGrayscaleMask(
        int width, int height, byte[] rgbaBottomUp, int rgbaOffset, string context)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (rgbaBottomUp == null)
            throw new ArgumentNullException(nameof(rgbaBottomUp));
        int need = rgbaOffset + width * height * 4;
        if (rgbaBottomUp.Length < need)
            throw new InvalidDataException("[Interlude deco] " + context + ": RGBA buffer too short");

        var mask = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            int srcY = height - 1 - y;
            for (int x = 0; x < width; x++)
            {
                int o = rgbaOffset + (srcY * width + x) * 4;
                mask[y * width + x] = GrayscaleMaskSample(
                    rgbaBottomUp[o], rgbaBottomUp[o + 1], rgbaBottomUp[o + 2], rgbaBottomUp[o + 3], context);
            }
        }

        return mask;
    }

    public static byte[] PackTopDownRgba(
        int width, int height, byte[] rgbaTopDown, int rgbaOffset, string context)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (rgbaTopDown == null)
            throw new ArgumentNullException(nameof(rgbaTopDown));
        int need = rgbaOffset + width * height * 4;
        if (rgbaTopDown.Length < need)
            throw new InvalidDataException("[Interlude deco] " + context + ": RGBA buffer too short");

        var rgba = new byte[width * height * 4];
        Array.Copy(rgbaTopDown, rgbaOffset, rgba, 0, rgba.Length);
        return rgba;
    }

    public static string ResolvePngOnDisk(string unityProjectRoot, string textureRef)
    {
        string asset = L2DecoTextureRefs.ToPngAssetPath(textureRef);
        if (string.IsNullOrEmpty(asset))
            return null;
        string rel = L2AssetPathCase.Resolve(unityProjectRoot, asset, out bool exists);
        return exists ? Path.Combine(unityProjectRoot, rel.Replace('/', Path.DirectorySeparatorChar)) : null;
    }

    public static string UnityProjectRootFromRepo(string repoRoot)
    {
        if (string.IsNullOrEmpty(repoRoot))
            return repoRoot;
        string nested = Path.Combine(repoRoot, "l2-unity");
        return Directory.Exists(Path.Combine(nested, "Assets")) ? nested : repoRoot;
    }

    public static string RepoRootFromUnity(string unityProjectRoot)
    {
        if (string.IsNullOrEmpty(unityProjectRoot))
            return unityProjectRoot;
        var parent = Directory.GetParent(unityProjectRoot);
        return parent != null && File.Exists(Path.Combine(parent.FullName, "AGENTS.md"))
            ? parent.FullName
            : unityProjectRoot;
    }

    public static float NonzeroFraction(byte[] mask)
    {
        if (mask == null || mask.Length == 0)
            return 0f;
        int nz = 0;
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i] != 0)
                nz++;
        }

        return nz / (float)mask.Length;
    }

    public static bool IsSolid255(byte[] mask)
    {
        if (mask == null || mask.Length == 0)
            return false;
        for (int i = 0; i < mask.Length; i++)
        {
            if (mask[i] != 255)
                return false;
        }

        return true;
    }
}