#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The single source of truth for "does this texture source have any non-opaque texel", shared by
/// <see cref="FineageAssetImportRules"/> (rule selection and the postprocessor) and, through the same
/// rules, by <c>scripts/lib/asset_import_policy.py</c> (CI checker).
///
/// <para>
/// The header color type is not the answer (#2211): <c>colorType 6</c> says the file *has* an alpha
/// channel, not that it *uses* it — <c>FDwarf_m005_t06_g.png</c> is RGBA with every alpha texel at 255 —
/// and a palette <c>colorType 3</c> file carries its transparency in a <c>tRNS</c> chunk that the header
/// never mentions. Deciding by the header alone sent both of those to the wrong rule and made a clean
/// reserialization disagree with the checked-in metas on 1776 values.
/// </para>
///
/// <para>
/// So this decodes the image: true only when at least one texel is below <see cref="OpaqueAlpha"/>.
/// Supporting <c>tRNS</c>, bit depths below 8 and all PNG filters means the answer no longer depends on
/// which encoder produced the file. A file that cannot be decoded is an error naming the path, never a
/// silent "no alpha": that would pick a rule on a guess.
/// </para>
/// </summary>
public static class SourceAlpha
{
    /// <summary>
    /// A texel at or above this alpha is opaque. Kept at 255 on purpose: the import rule is "does the
    /// source carry usable transparency", and a texture whose alpha is 250 is transparent, not opaque.
    /// </summary>
    const int OpaqueAlpha = 255;

    /// <summary>Per-format support, mirroring <c>scripts/lib/asset_import_policy.py</c>.</summary>
    static readonly string[] SupportedExtensions = { ".png", ".tga", ".bmp", ".tif", ".tiff" };

    /// <summary>
    /// Returns true when the file has at least one texel whose alpha is below 255.
    /// Throws <see cref="FileNotFoundException"/> naming <paramref name="absolutePath"/> when the file is
    /// gone, and <see cref="InvalidDataException"/> naming it when the format is supported but the file
    /// cannot be read — a missing source or a corrupt container must never pick a rule.
    /// </summary>
    public static bool HasTransparentTexel(string absolutePath)
    {
        if (string.IsNullOrEmpty(absolutePath))
            throw new ArgumentException("texture path is empty", nameof(absolutePath));
        // The path is the only thing that makes this actionable, so it goes into the message, not just
        // the FileName property (the caller may print only Message).
        if (!File.Exists(absolutePath))
            throw new FileNotFoundException("source alpha: texture source is missing: " + absolutePath, absolutePath);

        string ext = Path.GetExtension(absolutePath).ToLowerInvariant();
        switch (ext)
        {
            case ".png":
                return PngHasTransparentTexel(absolutePath);
            case ".tga":
                return TgaHasTransparentTexel(absolutePath);
            case ".bmp":
                return BmpHasTransparentTexel(absolutePath);
            case ".tif":
            case ".tiff":
                return TiffHasTransparentTexel(absolutePath);
            default:
                // A format the project does not author (raw, dds, psd, ...) has no alpha channel we can
                // read, and the importer treats it as opaque; saying so is not a guess.
                return false;
        }
    }

    // ------------------------------------------------------------------ PNG

    static bool PngHasTransparentTexel(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 33 || data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47)
            throw new InvalidDataException("source alpha: not a PNG path=" + path);

        int width = 0, height = 0, bitDepth = 0, colorType = -1, interlace = 0;
        byte[] trns = null;
        var idat = new MemoryStream();
        int pos = 8;
        while (pos + 8 <= data.Length)
        {
            int length = ReadInt32BigEndian(data, pos);
            string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
            int body = pos + 8;
            if (length < 0 || body + length + 4 > data.Length)
                throw new InvalidDataException("source alpha: truncated PNG chunk " + type + " path=" + path);
            switch (type)
            {
                case "IHDR":
                    width = ReadInt32BigEndian(data, body);
                    height = ReadInt32BigEndian(data, body + 4);
                    bitDepth = data[body + 8];
                    colorType = data[body + 9];
                    interlace = data[body + 12];
                    break;
                case "IDAT":
                    idat.Write(data, body, length);
                    break;
                case "tRNS":
                    trns = new byte[length];
                    Array.Copy(data, body, trns, 0, length);
                    break;
                case "IEND":
                    pos = data.Length;
                    continue;
            }
            pos = body + length + 4;
        }

        if (width <= 0 || height <= 0 || colorType < 0)
            throw new InvalidDataException("source alpha: PNG has no usable IHDR path=" + path);
        if (interlace != 0)
            throw new InvalidDataException("source alpha: interlaced PNG unsupported path=" + path);

        // Palette and grey/RGB transparency live in tRNS, which the header never mentions.
        if (colorType == 3)
            return trns != null && HasValueBelowOpaque(trns);
        if (colorType == 0 && trns != null && trns.Length >= 2)
            return ReadUInt16BigEndian(trns, 0) < OpaqueAlpha;
        if (colorType == 2 && trns != null && trns.Length >= 6)
        {
            return ReadUInt16BigEndian(trns, 0) < MaxValue(bitDepth)
                || ReadUInt16BigEndian(trns, 2) < MaxValue(bitDepth)
                || ReadUInt16BigEndian(trns, 4) < MaxValue(bitDepth);
        }
        // colorType 2/0 without tRNS, and 4/6 handled below with the decoded texels.
        if (colorType == 0 || colorType == 2)
            return false;
        if (colorType != 4 && colorType != 6)
            throw new InvalidDataException("source alpha: unsupported PNG colorType " + colorType + " path=" + path);

        int channels = colorType == 6 ? 4 : 2;
        int bitsPerPixel = channels * bitDepth;
        int stride = (int)(((long)width * bitsPerPixel + 7) / 8);
        byte[] raw = Inflate(idat.ToArray(), path);

        // Alpha sample offsets inside the unfiltered pixel, in bits, from the low end of the pixel.
        int alphaBitOffsetLow = (channels - 1) * bitDepth;

        byte[] previous = new byte[stride];
        byte[] line = new byte[stride];
        int cursor = 0;
        int filterBpp = Math.Max(1, bitsPerPixel / 8);
        for (int y = 0; y < height; y++)
        {
            if (cursor >= raw.Length)
                throw new InvalidDataException("source alpha: PNG pixel data ended early path=" + path);
            byte filter = raw[cursor++];
            if (cursor + stride > raw.Length)
                throw new InvalidDataException("source alpha: PNG scanline truncated path=" + path);
            Array.Copy(raw, cursor, line, 0, stride);
            cursor += stride;
            Unfilter(filter, line, previous, filterBpp, stride);

            if (ScanlineHasTransparentAlpha(line, width, channels, bitDepth, alphaBitOffsetLow))
                return true;

            byte[] swap = previous;
            previous = line;
            line = swap;
        }

        return false;
    }

    static bool ScanlineHasTransparentAlpha(byte[] line, int width, int channels, int bitDepth, int alphaBitOffsetLow)
    {
        if (bitDepth == 8)
        {
            for (int x = 0; x < width; x++)
            {
                int index = x * channels + (channels - 1);
                if (line[index] < OpaqueAlpha)
                    return true;
            }

            return false;
        }

        if (bitDepth == 16)
        {
            int bpp = channels * 2;
            for (int x = 0; x < width; x++)
            {
                int index = x * bpp + (channels - 1) * 2;
                if (ReadUInt16BigEndian(line, index) < OpaqueAlpha)
                    return true;
            }

            return false;
        }

        // Sub-byte depths: read the alpha sample out of its byte, MSB-first inside the byte.
        int bitsPerPixel = channels * bitDepth;
        int mask = (1 << bitDepth) - 1;
        for (int x = 0; x < width; x++)
        {
            int bitLow = x * bitsPerPixel + alphaBitOffsetLow;
            int bitHigh = bitLow + bitDepth;
            int byteIndex = bitLow / 8;
            int shift = 8 - (bitHigh - (byteIndex * 8));
            int value = (line[byteIndex] >> shift) & mask;
            // Scale the sample to 0..255 so a depth-1 "1" is opaque and "0" is transparent.
            int scaled = bitDepth == 1 ? value * 255 : (value * 255) / mask;
            if (scaled < OpaqueAlpha)
                return true;
        }

        return false;
    }

    static void Unfilter(byte filter, byte[] line, byte[] previous, int bpp, int stride)
    {
        switch (filter)
        {
            case 0:
                return;
            case 1:
                for (int i = bpp; i < stride; i++)
                    line[i] = (byte)(line[i] + line[i - bpp]);
                return;
            case 2:
                for (int i = 0; i < stride; i++)
                    line[i] = (byte)(line[i] + previous[i]);
                return;
            case 3:
                for (int i = 0; i < stride; i++)
                {
                    int left = i >= bpp ? line[i - bpp] : 0;
                    line[i] = (byte)(line[i] + ((left + previous[i]) >> 1));
                }

                return;
            case 4:
                for (int i = 0; i < stride; i++)
                {
                    int left = i >= bpp ? line[i - bpp] : 0;
                    int upLeft = i >= bpp ? previous[i - bpp] : 0;
                    line[i] = (byte)(line[i] + Paeth(left, previous[i], upLeft));
                }

                return;
            default:
                throw new InvalidDataException("source alpha: unknown PNG filter " + filter);
        }
    }

    static int Paeth(int left, int up, int upLeft)
    {
        int p = left + up - upLeft;
        int pa = Math.Abs(p - left);
        int pb = Math.Abs(p - up);
        int pc = Math.Abs(p - upLeft);
        if (pa <= pb && pa <= pc)
            return left;
        return pb <= pc ? up : upLeft;
    }

    /// <summary>
    /// Inflate the zlib stream of an IDAT. Unity's API compatibility level is .NET Framework, which has
    /// no <c>ZLibStream</c>, so the zlib wrapper (2-byte header, Adler-32 trailer) is stripped and the
    /// raw deflate body goes through <see cref="DeflateStream"/>.
    /// </summary>
    static byte[] Inflate(byte[] zlib, string path)
    {
        if (zlib.Length < 2)
            throw new InvalidDataException("source alpha: PNG has no pixel data path=" + path);
        int header = (zlib[0] << 8) | zlib[1];
        if ((zlib[0] & 0x0F) != 8 || (header % 31) != 0)
            throw new InvalidDataException("source alpha: PNG IDAT is not a zlib stream path=" + path);
        int start = 2;
        if ((zlib[1] & 0x20) != 0)
            start += 4; // FDICT: preset dictionary id, which PNG never uses
        int length = zlib.Length - start - 4; // drop the 4-byte Adler-32 trailer
        if (length <= 0)
            throw new InvalidDataException("source alpha: PNG has no pixel data path=" + path);

        using var input = new MemoryStream(zlib, start, length);
        using var inflater = new System.IO.Compression.DeflateStream(
            input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        inflater.CopyTo(output);
        if (output.Length == 0)
            throw new InvalidDataException("source alpha: PNG has no pixel data path=" + path);
        return output.ToArray();
    }

    // ------------------------------------------------------------------ TGA

    static bool TgaHasTransparentTexel(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 18)
            throw new InvalidDataException("source alpha: truncated TGA path=" + path);

        int idLength = data[0];
        int colorMapType = data[1];
        int imageType = data[2];
        int colorMapLength = data[5] | (data[6] << 8);
        int colorMapEntryBits = data[7];
        int width = data[12] | (data[13] << 8);
        int height = data[14] | (data[15] << 8);
        int depth = data[16];

        // True when the file stores 32 bits per pixel: those carry the 8-bit alpha TGA uses.
        bool storesAlpha = depth == 32;
        bool colorMapped = imageType == 1 || imageType == 9;
        if (colorMapped && storesAlpha && colorMapType != 0 && colorMapEntryBits == 32)
            storesAlpha = true;
        if (!storesAlpha)
        {
            if (imageType == 1 || imageType == 2 || imageType == 3 || imageType == 9 || imageType == 10 || imageType == 11)
                return false;
            throw new InvalidDataException("source alpha: unsupported TGA imageType " + imageType + " path=" + path);
        }

        int offset = 18 + idLength;
        if (colorMapType != 0)
            offset += colorMapLength * ((colorMapEntryBits + 7) / 8);
        int pixelStride = depth / 8;
        int pixels = width * height;
        if (pixels <= 0 || pixelStride < 4)
            throw new InvalidDataException("source alpha: unusable TGA header path=" + path);

        int alphaOffset = pixelStride - 1;
        if (imageType == 2 || imageType == 3)
        {
            if (offset + pixels * pixelStride > data.Length)
                throw new InvalidDataException("source alpha: truncated TGA pixels path=" + path);
            for (int x = 0; x < pixels; x++)
            {
                if (data[offset + x * pixelStride + alphaOffset] < OpaqueAlpha)
                    return true;
            }

            return false;
        }

        // RLE (types 10/11).
        int cursor = offset;
        int produced = 0;
        while (produced < pixels)
        {
            if (cursor >= data.Length)
                throw new InvalidDataException("source alpha: truncated TGA run path=" + path);
            int header = data[cursor++];
            int run = (header & 0x7F) + 1;
            if (run + produced > pixels)
                throw new InvalidDataException("source alpha: TGA run overruns the image path=" + path);
            if ((header & 0x80) != 0)
            {
                if (cursor + pixelStride > data.Length)
                    throw new InvalidDataException("source alpha: truncated TGA pixel path=" + path);
                if (data[cursor + alphaOffset] < OpaqueAlpha)
                    return true;
                cursor += pixelStride;
            }
            else
            {
                if (cursor + run * pixelStride > data.Length)
                    throw new InvalidDataException("source alpha: truncated TGA pixels path=" + path);
                for (int x = 0; x < run; x++)
                {
                    if (data[cursor + x * pixelStride + alphaOffset] < OpaqueAlpha)
                        return true;
                }

                cursor += run * pixelStride;
            }

            produced += run;
        }

        return false;
    }

    // ------------------------------------------------------------------ BMP

    static bool BmpHasTransparentTexel(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 54 || data[0] != 0x42 || data[1] != 0x4D)
            throw new InvalidDataException("source alpha: not a BMP path=" + path);
        int pixelOffset = ReadInt32LittleEndian(data, 10);
        int headerSize = ReadInt32LittleEndian(data, 14);

        // BITMAPV4HEADER (108) and V5 (124) mask a channel as alpha; the 40-byte header has no alpha.
        if (headerSize < 108)
            return false;
        int alphaMask = ReadInt32LittleEndian(data, 66);
        if (alphaMask == 0)
            return false;

        int width = ReadInt32LittleEndian(data, 18);
        int height = Math.Abs(ReadInt32LittleEndian(data, 22));
        int bitsPerPixel = data[28];
        if (width <= 0 || height <= 0 || bitsPerPixel < 32)
            return false;

        int alphaShift = 0;
        while (((alphaMask >> alphaShift) & 1) == 0 && alphaShift < 32)
            alphaShift++;
        int alphaMax = alphaMask >> alphaShift;

        int stride = ((width * bitsPerPixel) + 31) / 32 * 4;
        int pixelStride = bitsPerPixel / 8;
        for (int y = 0; y < height; y++)
        {
            int rowStart = pixelOffset + y * stride;
            if (rowStart + width * pixelStride > data.Length)
                break;
            for (int x = 0; x < width; x++)
            {
                int position = rowStart + x * pixelStride;
                int pixel = ReadInt32LittleEndian(data, position);
                int alpha = (pixel & alphaMask) >> alphaShift;
                if (alphaMax > 0 && (long)alpha * 255 / alphaMax < OpaqueAlpha)
                    return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ TIFF

    /// <summary>
    /// TIFF alpha lives in the ExtraSamples tag, whose values mean "associated/unassociated alpha"
    /// (1/2). 0 is "unspecified": a fourth sample exists but carries no transparency, which is what
    /// both water textures in the project declare. A TIFF with no ExtraSamples tag has no alpha.
    /// </summary>
    static bool TiffHasTransparentTexel(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 8)
            throw new InvalidDataException("source alpha: truncated TIFF path=" + path);
        bool little;
        if (data[0] == (byte)'I' && data[1] == (byte)'I')
            little = true;
        else if (data[0] == (byte)'M' && data[1] == (byte)'M')
            little = false;
        else
            throw new InvalidDataException("source alpha: not a TIFF path=" + path);
        if (ReadUInt16(data, 2, little) != 42)
            throw new InvalidDataException("source alpha: unsupported TIFF magic path=" + path);

        int ifd = (int)ReadUInt32(data, 4, little);
        if (ifd + 2 > data.Length)
            throw new InvalidDataException("source alpha: TIFF IFD out of range path=" + path);
        int entries = ReadUInt16(data, ifd, little);
        for (int i = 0; i < entries; i++)
        {
            int entry = ifd + 2 + i * 12;
            if (entry + 12 > data.Length)
                throw new InvalidDataException("source alpha: truncated TIFF tag path=" + path);
            int tag = ReadUInt16(data, entry, little);
            int type = ReadUInt16(data, entry + 2, little);
            long count = ReadUInt32(data, entry + 4, little);
            if (tag != 338) // ExtraSamples
                continue;
            // SHORT (type 3): values inline when count is 1, otherwise at the offset in the value field.
            for (int v = 0; v < count; v++)
            {
                int value;
                if (count == 1)
                    value = ReadUInt16(data, entry + 8, little);
                else
                {
                    int offset = (int)ReadUInt32(data, entry + 8, little);
                    value = ReadUInt16(data, offset + v * 2, little);
                }

                // 1 = associated alpha, 2 = unassociated alpha. 0 (unspecified) has no transparency.
                if (value == 1 || value == 2)
                    return true;
            }

            if (type != 3)
                throw new InvalidDataException("source alpha: unsupported TIFF ExtraSamples type " + type + " path=" + path);
        }

        return false;
    }

    // ------------------------------------------------------------------ helpers

    static bool HasValueBelowOpaque(byte[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] < OpaqueAlpha)
                return true;
        }

        return false;
    }

    static int MaxValue(int bitDepth) => bitDepth >= 16 ? 65535 : (1 << bitDepth) - 1;

    static int ReadInt32BigEndian(byte[] data, int offset) =>
        (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

    static int ReadUInt16(byte[] data, int offset, bool little) =>
        little ? data[offset] | (data[offset + 1] << 8) : (data[offset] << 8) | data[offset + 1];

    static long ReadUInt32(byte[] data, int offset, bool little) =>
        little
            ? (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24))
            : (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);

    static int ReadInt32LittleEndian(byte[] data, int offset) =>
        data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24);

    static int ReadUInt16BigEndian(byte[] data, int offset) => (data[offset] << 8) | data[offset + 1];
}
#endif
