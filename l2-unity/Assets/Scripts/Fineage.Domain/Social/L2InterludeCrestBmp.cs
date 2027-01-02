using System;
using System.IO;

/// <summary>Validates Interlude client pledge crest upload BMP (8-bit indexed).</summary>
public static class L2InterludeCrestBmp
{
    public const int ExpectedBitsPerPixel = 8;

    public sealed class ValidationResult
    {
        public bool Ok;
        public string Error;
        public int Width;
        public int Height;
    }

    public static ValidationResult ValidateForKind(ReadOnlySpan<byte> bmp, int kind)
    {
        var result = new ValidationResult();
        if (!L2InterludeCrestKind.TryGetPixelSize(kind, out int expectW, out int expectH))
        {
            result.Error = "Unknown crest kind " + kind + ".";
            return result;
        }

        if (!TryReadIndexedPixels(bmp, out int w, out int h, out int bpp, out _, out string err))
        {
            result.Error = err;
            return result;
        }

        if (bpp != ExpectedBitsPerPixel)
        {
            result.Error = "Crest BMP must be 8-bit indexed (256 colors); got " + bpp + " bpp.";
            return result;
        }

        if (w != expectW || h != expectH)
        {
            result.Error = "Crest BMP must be " + expectW + "×" + expectH + " pixels; got " + w + "×" + h + ".";
            return result;
        }

        result.Ok = true;
        result.Width = w;
        result.Height = h;
        return result;
    }

    public static bool TryReadIndexedPixels(
        ReadOnlySpan<byte> bmp,
        out int width,
        out int height,
        out int bpp,
        out byte[] paletteArgb,
        out string error)
    {
        width = 0;
        height = 0;
        bpp = 0;
        paletteArgb = Array.Empty<byte>();
        error = null;

        if (bmp.Length < 54)
        {
            error = "Crest BMP is too short for a header.";
            return false;
        }

        if (bmp[0] != (byte)'B' || bmp[1] != (byte)'M')
        {
            error = "Crest BMP must start with the BM signature.";
            return false;
        }

        int dataOffset = ReadLeInt32(bmp, 10);
        width = ReadLeInt32(bmp, 18);
        int rawHeight = ReadLeInt32(bmp, 22);
        bpp = ReadLeUInt16(bmp, 28);
        int clrUsed = ReadLeInt32(bmp, 46);
        height = rawHeight < 0 ? -rawHeight : rawHeight;

        if (dataOffset < 0 || dataOffset >= bmp.Length)
        {
            error = "Crest BMP has an invalid pixel offset.";
            return false;
        }

        int paletteColors = clrUsed > 0 ? clrUsed : (bpp <= 8 ? 1 << bpp : 0);
        if (paletteColors <= 0)
        {
            error = "Crest BMP has no palette.";
            return false;
        }

        int paletteBytes = paletteColors * 4;
        if (14 + 40 + paletteBytes > dataOffset)
        {
            error = "Crest BMP palette does not fit before pixel data.";
            return false;
        }

        paletteArgb = new byte[paletteColors * 4];
        int paletteStart = 14 + 40;
        for (int i = 0; i < paletteColors; i++)
        {
            int p = paletteStart + i * 4;
            byte b = bmp[p];
            byte g = bmp[p + 1];
            byte r = bmp[p + 2];
            byte a = 255;
            paletteArgb[i * 4] = r;
            paletteArgb[i * 4 + 1] = g;
            paletteArgb[i * 4 + 2] = b;
            paletteArgb[i * 4 + 3] = a;
        }

        return true;
    }

    /// <summary>Top-left origin RGBA32 row-major (for DXT1 encoding).</summary>
    public static bool TryDecodeToRgba32(ReadOnlySpan<byte> bmp, out byte[] rgba, out int width, out int height, out string error)
    {
        rgba = null;
        width = 0;
        height = 0;
        if (!TryReadIndexedPixels(bmp, out width, out height, out int bpp, out byte[] palette, out error))
            return false;

        if (bpp != 8)
        {
            error = "Only 8-bit indexed BMP is supported for crest upload.";
            return false;
        }

        int rawHeight = ReadLeInt32(bmp, 22);
        bool topDown = rawHeight < 0;
        int dataOffset = ReadLeInt32(bmp, 10);
        int rowBytes = ((width * bpp + 31) / 32) * 4;
        rgba = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            int srcY = topDown ? y : height - 1 - y;
            int rowStart = dataOffset + srcY * rowBytes;
            for (int x = 0; x < width; x++)
            {
                if (rowStart + x >= bmp.Length)
                {
                    error = "Crest BMP pixel data is truncated.";
                    return false;
                }

                int palIndex = bmp[rowStart + x];
                int pi = palIndex * 4;
                int dst = (y * width + x) * 4;
                rgba[dst] = palette[pi];
                rgba[dst + 1] = palette[pi + 1];
                rgba[dst + 2] = palette[pi + 2];
                rgba[dst + 3] = palette[pi + 3];
            }
        }

        return true;
    }

    public static byte[] ReadFileBytes(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath))
            throw new ArgumentException("Crest BMP path is empty.", nameof(absolutePath));
        return File.ReadAllBytes(absolutePath);
    }

    static int ReadLeInt32(ReadOnlySpan<byte> b, int o) =>
        b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);

    static int ReadLeUInt16(ReadOnlySpan<byte> b, int o) => b[o] | (b[o + 1] << 8);
}