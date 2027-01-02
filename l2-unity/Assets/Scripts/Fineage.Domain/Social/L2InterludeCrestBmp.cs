using System;
using System.IO;

/// <summary>Validates Interlude client pledge crest upload BMP (8-bit indexed).</summary>
public static class L2InterludeCrestBmp
{
    public const int ExpectedBitsPerPixel = 8;
    const int MaxCrestDimension = 64;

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
        if (!L2InterludeCrestKind.TryGetVisiblePixelSize(kind, out int expectW, out int expectH))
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

        if (bmp.Length < 14 + 4)
        {
            error = "Crest BMP is too short for a header.";
            return false;
        }

        if (bmp[0] != (byte)'B' || bmp[1] != (byte)'M')
        {
            error = "Crest BMP must start with the BM signature.";
            return false;
        }

        int dibHeaderSize = ReadLeInt32(bmp, 14);
        if (dibHeaderSize < 40 || 14 + dibHeaderSize > bmp.Length)
        {
            error = "Crest BMP has an invalid DIB header size " + dibHeaderSize + ".";
            return false;
        }

        int compression = dibHeaderSize >= 16 + 16 ? ReadLeInt32(bmp, 14 + 16) : 0;
        if (compression != 0)
        {
            error = "Crest BMP must be uncompressed; compression type " + compression + " is not supported.";
            return false;
        }

        int dataOffset = ReadLeInt32(bmp, 10);
        width = ReadLeInt32(bmp, 18);
        int rawHeight = ReadLeInt32(bmp, 22);
        bpp = ReadLeUInt16(bmp, 28);
        int clrUsed = dibHeaderSize >= 32 ? ReadLeInt32(bmp, 14 + 32) : 0;
        height = rawHeight < 0 ? -rawHeight : rawHeight;

        if (width <= 0 || height <= 0 || width > MaxCrestDimension || height > MaxCrestDimension)
        {
            error = "Crest BMP dimensions " + width + "×" + height + " are out of range.";
            return false;
        }

        if (dataOffset < 0 || dataOffset >= bmp.Length)
        {
            error = "Crest BMP has an invalid pixel offset.";
            return false;
        }

        int paletteColors = clrUsed > 0 ? clrUsed : bpp > 0 && bpp <= 8 ? 1 << bpp : 0;
        if (paletteColors <= 0 || paletteColors > 256)
        {
            error = "Crest BMP palette size is invalid.";
            return false;
        }

        int paletteBytes = paletteColors * 4;
        int paletteStart = 14 + dibHeaderSize;
        if (paletteStart + paletteBytes > dataOffset || paletteStart + paletteBytes > bmp.Length)
        {
            error = "Crest BMP palette does not fit before pixel data.";
            return false;
        }

        paletteArgb = new byte[paletteColors * 4];
        for (int i = 0; i < paletteColors; i++)
        {
            int p = paletteStart + i * 4;
            if (p + 3 >= bmp.Length)
            {
                error = "Crest BMP palette is truncated.";
                return false;
            }

            byte b = bmp[p];
            byte g = bmp[p + 1];
            byte r = bmp[p + 2];
            paletteArgb[i * 4] = r;
            paletteArgb[i * 4 + 1] = g;
            paletteArgb[i * 4 + 2] = b;
            paletteArgb[i * 4 + 3] = 255;
        }

        return true;
    }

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

        int paletteColors = palette.Length / 4;
        int rawHeight = ReadLeInt32(bmp, 22);
        bool topDown = rawHeight < 0;
        int dataOffset = ReadLeInt32(bmp, 10);
        int rowBytes = ((width * bpp + 31) / 32) * 4;
        long pixelEnd = (long)dataOffset + (long)rowBytes * height;
        if (pixelEnd > bmp.Length)
        {
            error = "Crest BMP pixel data exceeds file size.";
            return false;
        }

        rgba = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            int srcY = topDown ? y : height - 1 - y;
            int rowStart = dataOffset + srcY * rowBytes;
            for (int x = 0; x < width; x++)
            {
                int idx = rowStart + x;
                if (idx >= bmp.Length)
                {
                    error = "Crest BMP pixel data is truncated.";
                    return false;
                }

                int palIndex = bmp[idx];
                if (palIndex >= paletteColors)
                {
                    error = "Crest BMP palette index " + palIndex + " is out of range.";
                    return false;
                }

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

    static int ReadLeInt32(ReadOnlySpan<byte> b, int o)
    {
        if (o < 0 || o + 4 > b.Length)
            return 0;
        return b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
    }

    static int ReadLeUInt16(ReadOnlySpan<byte> b, int o)
    {
        if (o < 0 || o + 2 > b.Length)
            return 0;
        return b[o] | (b[o + 1] << 8);
    }
}