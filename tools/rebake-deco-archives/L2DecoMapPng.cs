using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

static class L2DecoMapPng
{
    public static void RegisterCodec()
    {
        L2DecoMapPngCodec.DecodeRgba = DecodeRgba;
    }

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