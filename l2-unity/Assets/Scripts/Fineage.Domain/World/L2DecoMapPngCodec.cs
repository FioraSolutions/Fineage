using System;

/// <summary>Pluggable PNG RGBA decode (ImageSharp in <c>tools/rebake-deco-archives</c>).</summary>
public static class L2DecoMapPngCodec
{
    public delegate bool DecodeHandler(byte[] pngBytes, out int width, out int height, out byte[] rgbaTopDown);

    public static DecodeHandler DecodeRgba;

    public static bool TryDecodeRgba(byte[] pngBytes, out int width, out int height, out byte[] rgbaTopDown)
    {
        width = 0;
        height = 0;
        rgbaTopDown = null;
        if (DecodeRgba == null)
            return false;
        return DecodeRgba(pngBytes, out width, out height, out rgbaTopDown);
    }
}