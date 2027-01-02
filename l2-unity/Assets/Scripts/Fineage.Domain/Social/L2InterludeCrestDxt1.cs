using System;

/// <summary>Decode / encode L2 pledge crest DDS payloads (DXT1; magic DDS ).</summary>
public static class L2InterludeCrestDxt1
{
    const int DdsHeaderSize = 128;
    static readonly byte[] DdsMagic = { (byte)'D', (byte)'D', (byte)'S', (byte)' ' };
    static readonly byte[] Dxt1FourCc = { (byte)'D', (byte)'X', (byte)'T', (byte)'1' };
    const int MaxDdsDimension = 64;

    public static bool TryDecodeDdsToRgba32(ReadOnlySpan<byte> dds, out byte[] rgba, out int width, out int height, out string error)
    {
        rgba = null;
        width = 0;
        height = 0;
        error = null;

        if (dds.Length < DdsHeaderSize + 8)
        {
            error = "Crest DDS payload is too short.";
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            if (dds[i] != DdsMagic[i])
            {
                error = "Crest payload is not DDS (missing DDS magic).";
                return false;
            }
        }

        int h = ReadLeInt32(dds, 12);
        int w = ReadLeInt32(dds, 16);
        if (w <= 0 || h <= 0 || w > MaxDdsDimension || h > MaxDdsDimension)
        {
            error = "Crest DDS has invalid dimensions " + w + "×" + h + ".";
            return false;
        }

        int payloadBytes = blocksBytes(w, h);
        if (payloadBytes <= 0 || DdsHeaderSize + payloadBytes > dds.Length)
        {
            error = "Crest DDS payload length does not match " + w + "×" + h + ".";
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            if (dds[84 + i] != Dxt1FourCc[i])
            {
                error = "Crest DDS is not DXT1.";
                return false;
            }
        }

        width = w;
        height = h;
        rgba = new byte[w * h * 4];
        int blocksX = (w + 3) / 4;
        int blocksY = (h + 3) / 4;
        int offset = DdsHeaderSize;

        for (int by = 0; by < blocksY; by++)
        {
            for (int bx = 0; bx < blocksX; bx++)
            {
                if (offset + 8 > dds.Length)
                {
                    error = "Crest DXT1 blocks are truncated.";
                    return false;
                }

                ushort c0 = ReadLeUInt16(dds, offset);
                ushort c1 = ReadLeUInt16(dds, offset + 2);
                uint bits = ReadLeUInt32(dds, offset + 4);
                offset += 8;

                DecodeRgb565Block(c0, c1, bits, bx * 4, by * 4, w, h, rgba);
            }
        }

        return true;
    }

    /// <summary>Encode visible RGBA into Interlude/aCis wire DDS (padded surface, single mip).</summary>
    public static byte[] EncodeVisibleRgbaToWireDds(byte[] visibleRgba, int visibleWidth, int visibleHeight, int wireWidth, int wireHeight)
    {
        if (visibleRgba == null)
            throw new ArgumentNullException(nameof(visibleRgba));
        if (visibleWidth <= 0 || visibleHeight <= 0 || wireWidth < visibleWidth || wireHeight < visibleHeight)
            throw new ArgumentException("Invalid crest encode dimensions.");
        if (visibleRgba.Length < visibleWidth * visibleHeight * 4)
            throw new ArgumentException("Visible RGBA buffer is too short.");

        var padded = new byte[wireWidth * wireHeight * 4];
        for (int y = 0; y < visibleHeight; y++)
        {
            int src = y * visibleWidth * 4;
            int dst = y * wireWidth * 4;
            Buffer.BlockCopy(visibleRgba, src, padded, dst, visibleWidth * 4);
        }

        return EncodeRgba32ToDxt1Dds(padded, wireWidth, wireHeight);
    }

    public static byte[] EncodeRgba32ToDxt1Dds(byte[] rgba, int width, int height)
    {
        if (rgba == null)
            throw new ArgumentNullException(nameof(rgba));
        if (width <= 0 || height <= 0 || width > MaxDdsDimension || height > MaxDdsDimension
            || rgba.Length < width * height * 4)
            throw new ArgumentException("Invalid RGBA buffer for crest encode.");

        int blocksX = (width + 3) / 4;
        int blocksY = (height + 3) / 4;
        int payload = DdsHeaderSize + blocksX * blocksY * 8;
        var dds = new byte[payload];
        WriteDxt1Header(dds, width, height);

        int offset = DdsHeaderSize;
        for (int by = 0; by < blocksY; by++)
        {
            for (int bx = 0; bx < blocksX; bx++)
                offset = WriteBlock(rgba, width, height, bx, by, dds, offset);
        }

        return dds;
    }

    public static bool ValidateWireBlobForKind(int kind, ReadOnlySpan<byte> dds, out string error)
    {
        error = null;
        if (!L2InterludeCrestKind.TryGetExpectedWireDdsByteLength(kind, out int expectLen))
        {
            error = "Unknown crest kind " + kind + ".";
            return false;
        }

        if (dds.Length != expectLen)
        {
            error = "Crest kind " + kind + " expects " + expectLen + " byte DDS; got " + dds.Length + ".";
            return false;
        }

        if (!L2InterludeCrestKind.TryGetWireDdsSize(kind, out int ew, out int eh))
            return false;

        if (dds.Length < 20)
        {
            error = "Crest DDS is too short.";
            return false;
        }

        int w = ReadLeInt32(dds, 16);
        int h = ReadLeInt32(dds, 12);
        if (w != ew || h != eh)
        {
            error = "Crest kind " + kind + " expects DDS " + ew + "×" + eh + "; header says " + w + "×" + h + ".";
            return false;
        }

        return TryDecodeDdsToRgba32(dds, out _, out _, out _, out error);
    }

    public static void CropToVisibleTopRows(byte[] paddedRgba, int paddedWidth, int paddedHeight, int visibleWidth, int visibleHeight, byte[] dest)
    {
        for (int y = 0; y < visibleHeight; y++)
        {
            int src = y * paddedWidth * 4;
            int dst = y * visibleWidth * 4;
            Buffer.BlockCopy(paddedRgba, src, dest, dst, visibleWidth * 4);
        }
    }

    static void WriteDxt1Header(byte[] dds, int width, int height)
    {
        dds[0] = (byte)'D';
        dds[1] = (byte)'D';
        dds[2] = (byte)'S';
        dds[3] = (byte)' ';
        WriteLeInt32(dds, 4, 124);
        WriteLeInt32(dds, 8, 0x000A1007);
        WriteLeInt32(dds, 12, height);
        WriteLeInt32(dds, 16, width);
        WriteLeInt32(dds, 20, Math.Max(1, width * height / 2));
        WriteLeInt32(dds, 76, 32);
        WriteLeInt32(dds, 80, 0x4);
        dds[84] = (byte)'D';
        dds[85] = (byte)'X';
        dds[86] = (byte)'T';
        dds[87] = (byte)'1';
        WriteLeInt32(dds, 88, blocksBytes(width, height));
    }

    static int blocksBytes(int w, int h) => ((w + 3) / 4) * ((h + 3) / 4) * 8;

    static int WriteBlock(byte[] rgba, int width, int height, int bx, int by, byte[] dds, int offset)
    {
        int[] px565 = new int[16];
        Rgb[] colors = new Rgb[16];
        for (int yy = 0; yy < 4; yy++)
        {
            for (int xx = 0; xx < 4; xx++)
            {
                int x = bx * 4 + xx;
                int y = by * 4 + yy;
                Rgb c = x < width && y < height
                    ? ReadRgb(rgba, width, x, y)
                    : new Rgb(0, 0, 0);
                colors[yy * 4 + xx] = c;
                px565[yy * 4 + xx] = RgbTo565(c);
            }
        }

        int[] extreme = FindExtreme(colors, px565);
        int i0 = extreme[0];
        int i1 = extreme[1];
        if (px565[i0] < px565[i1])
        {
            int t = i0;
            i0 = i1;
            i1 = t;
        }

        ushort c0 = (ushort)px565[i0];
        ushort c1 = (ushort)px565[i1];
        Rgb[] palette = BuildEncodePalette(c0, c1);
        uint bits = 0;
        for (int i = 0; i < 16; i++)
        {
            int best = 0;
            int bestDist = int.MaxValue;
            for (int pi = 0; pi < 4; pi++)
            {
                int d = Distance(colors[i], palette[pi]);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = pi;
                }
            }

            bits |= (uint)best << (i * 2);
        }

        WriteLeUInt16(dds, offset, c0);
        WriteLeUInt16(dds, offset + 2, c1);
        WriteLeUInt32(dds, offset + 4, bits);
        return offset + 8;
    }

    static Rgb[] BuildEncodePalette(ushort c0, ushort c1)
    {
        Rgb r0 = Rgb565ToRgb(c0);
        Rgb r1 = Rgb565ToRgb(c1);
        if (c0 <= c1)
            return new[] { r0, r1, AverageRgb(r0, r1), r0 };

        return new[]
        {
            r0,
            r1,
            new Rgb((2 * r0.R + r1.R + 1) / 3, (2 * r0.G + r1.G + 1) / 3, (2 * r0.B + r1.B + 1) / 3),
            new Rgb((r0.R + 2 * r1.R + 1) / 3, (r0.G + 2 * r1.G + 1) / 3, (r0.B + 2 * r1.B + 1) / 3),
        };
    }

    static Rgb[] BuildDecodePalette(ushort c0, ushort c1)
    {
        Rgb r0 = Rgb565ToRgb(c0);
        Rgb r1 = Rgb565ToRgb(c1);
        if (c0 > c1)
        {
            return new[]
            {
                r0,
                r1,
                new Rgb((2 * r0.R + r1.R + 1) / 3, (2 * r0.G + r1.G + 1) / 3, (2 * r0.B + r1.B + 1) / 3),
                new Rgb((r0.R + 2 * r1.R + 1) / 3, (r0.G + 2 * r1.G + 1) / 3, (r0.B + 2 * r1.B + 1) / 3),
            };
        }

        return new[] { r0, r1, AverageRgb(r0, r1), r0 };
    }

    static Rgb AverageRgb(Rgb a, Rgb b) => new Rgb((a.R + b.R) / 2, (a.G + b.G) / 2, (a.B + b.B) / 2);

    static int[] FindExtreme(Rgb[] colors, int[] px565)
    {
        int best = int.MinValue;
        int a = 0;
        int b = 1;
        for (int i = 0; i < colors.Length - 1; i++)
        {
            for (int j = i + 1; j < colors.Length; j++)
            {
                int d = Distance(colors[i], colors[j]);
                if (d > best)
                {
                    best = d;
                    a = i;
                    b = j;
                }
            }
        }

        return new[] { a, b };
    }

    static void DecodeRgb565Block(ushort c0, ushort c1, uint bits, int blockX, int blockY, int width, int height, byte[] rgba)
    {
        Rgb[] pal = BuildDecodePalette(c0, c1);
        bool transparentMode = c0 <= c1;

        for (int i = 0; i < 16; i++)
        {
            int code = (int)((bits >> (i * 2)) & 3);
            int xx = i % 4;
            int yy = i / 4;
            int x = blockX + xx;
            int y = blockY + yy;
            if (x >= width || y >= height)
                continue;
            Rgb c = pal[code];
            int dst = (y * width + x) * 4;
            rgba[dst] = (byte)c.R;
            rgba[dst + 1] = (byte)c.G;
            rgba[dst + 2] = (byte)c.B;
            rgba[dst + 3] = transparentMode && code == 3 ? (byte)0 : (byte)255;
        }
    }

    struct Rgb
    {
        public int R;
        public int G;
        public int B;

        public Rgb(int r, int g, int b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    static Rgb ReadRgb(byte[] rgba, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return new Rgb(rgba[i], rgba[i + 1], rgba[i + 2]);
    }

    static int RgbTo565(Rgb c)
    {
        int r = c.R >> 3;
        int g = c.G >> 2;
        int b = c.B >> 3;
        return (r << 11) | (g << 5) | b;
    }

    static Rgb Rgb565ToRgb(ushort v)
    {
        int r5 = (v >> 11) & 0x1F;
        int g6 = (v >> 5) & 0x3F;
        int b5 = v & 0x1F;
        return new Rgb(Expand5(r5), Expand6(g6), Expand5(b5));
    }

    static int Expand5(int v) => (v << 3) | (v >> 2);
    static int Expand6(int v) => (v << 2) | (v >> 4);

    static int Distance(Rgb a, Rgb b)
    {
        int dr = a.R - b.R;
        int dg = a.G - b.G;
        int db = a.B - b.B;
        return dr * dr + dg * dg + db * db;
    }

    static int ReadLeInt32(ReadOnlySpan<byte> b, int o)
    {
        if (o < 0 || o + 4 > b.Length)
            return 0;
        return b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
    }

    static uint ReadLeUInt32(ReadOnlySpan<byte> b, int o) => (uint)ReadLeInt32(b, o);

    static ushort ReadLeUInt16(ReadOnlySpan<byte> b, int o) => (ushort)(b[o] | (b[o + 1] << 8));

    static void WriteLeInt32(byte[] b, int o, int v)
    {
        b[o] = (byte)v;
        b[o + 1] = (byte)(v >> 8);
        b[o + 2] = (byte)(v >> 16);
        b[o + 3] = (byte)(v >> 24);
    }

    static void WriteLeUInt16(byte[] b, int o, ushort v)
    {
        b[o] = (byte)v;
        b[o + 1] = (byte)(v >> 8);
    }

    static void WriteLeUInt32(byte[] b, int o, uint v) => WriteLeInt32(b, o, unchecked((int)v));
}