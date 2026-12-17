using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Fineage.Client.Domain.Tests;

internal static class L2DecoTestPngCodec
{
    static L2DecoTestPngCodec()
    {
        L2DecoMapPngCodec.DecodeRgba = DecodeRgba;
    }

    internal static void EnsureRegistered() => _ = typeof(L2DecoTestPngCodec);

    static bool DecodeRgba(byte[] pngBytes, out int width, out int height, out byte[] rgbaTopDown)
    {
        width = 0;
        height = 0;
        rgbaTopDown = null;
        if (pngBytes == null || pngBytes.Length == 0)
            return false;
        using var ms = new MemoryStream(pngBytes, false);
        using Image<Rgba32> image = Image.Load<Rgba32>(ms);
        width = image.Width;
        height = image.Height;
        rgbaTopDown = new byte[width * height * 4];
        image.CopyPixelDataTo(rgbaTopDown);
        return true;
    }
}