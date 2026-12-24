#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>
/// Pure-CPU linear bilinear resizer for terrain overlay textures and AlphaMap masks.
/// Uses corner-aligned coordinates matching <c>L2_TerrainSplatUv</c>:
/// <c>srcX = x * srcW / dstW</c> (clamped to <c>[0, srcW - 1]</c>),
/// <c>srcY = y * srcH / dstH</c> (clamped to <c>[0, srcH - 1]</c>),
/// in Unity's own bottom-up pixel array row order (row 0 at bottom) with no extra flip and no GPU/sRGB Graphics.Blit.
/// For whole-number scale ratios k = dst / src, <c>dst[x * k, y * k] == src[x, y]</c> bit-for-bit.
/// </summary>
public static class L2TerrainMaskResizer
{
    public static Color32[] ResizeBilinearCornerAligned(Color32[] src, int srcW, int srcH, int dstW, int dstH)
    {
        if (src == null)
            throw new ArgumentNullException(nameof(src));
        if (srcW <= 0 || srcH <= 0)
            throw new ArgumentOutOfRangeException(nameof(srcW), "source dimensions must be positive");
        if (dstW <= 0 || dstH <= 0)
            throw new ArgumentOutOfRangeException(nameof(dstW), "destination dimensions must be positive");
        if (src.Length < srcW * srcH)
            throw new ArgumentException("source pixel buffer is smaller than srcW * srcH", nameof(src));

        if (srcW == dstW && srcH == dstH)
        {
            var copy = new Color32[srcW * srcH];
            Array.Copy(src, copy, copy.Length);
            return copy;
        }

        var dst = new Color32[dstW * dstH];
        int maxSrcX = srcW - 1;
        int maxSrcY = srcH - 1;

        for (int y = 0; y < dstH; y++)
        {
            double sy = (double)y * srcH / dstH;
            int y0, y1;
            double fy;
            if (sy >= maxSrcY)
            {
                y0 = maxSrcY;
                y1 = maxSrcY;
                fy = 0.0;
            }
            else
            {
                y0 = (int)Math.Floor(sy);
                y1 = y0 + 1;
                fy = sy - y0;
            }

            int row0 = y0 * srcW;
            int row1 = y1 * srcW;
            int dstRow = y * dstW;

            for (int x = 0; x < dstW; x++)
            {
                double sx = (double)x * srcW / dstW;
                int x0, x1;
                double fx;
                if (sx >= maxSrcX)
                {
                    x0 = maxSrcX;
                    x1 = maxSrcX;
                    fx = 0.0;
                }
                else
                {
                    x0 = (int)Math.Floor(sx);
                    x1 = x0 + 1;
                    fx = sx - x0;
                }

                Color32 c00 = src[row0 + x0];
                Color32 c10 = src[row0 + x1];
                Color32 c01 = src[row1 + x0];
                Color32 c11 = src[row1 + x1];

                double w00 = (1.0 - fx) * (1.0 - fy);
                double w10 = fx * (1.0 - fy);
                double w01 = (1.0 - fx) * fy;
                double w11 = fx * fy;

                byte r = (byte)Math.Clamp((int)Math.Round(c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11), 0, 255);
                byte g = (byte)Math.Clamp((int)Math.Round(c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11), 0, 255);
                byte b = (byte)Math.Clamp((int)Math.Round(c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11), 0, 255);
                byte a = (byte)Math.Clamp((int)Math.Round(c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11), 0, 255);

                dst[dstRow + x] = new Color32(r, g, b, a);
            }
        }

        return dst;
    }

    public static Color32[] ResizeTextureCornerAligned(Texture2D source, int dstW, int dstH)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));
        if (!source.isReadable)
        {
            string msg = "[Interlude terrain] Texture '" + source.name + "' is not CPU-readable; cannot perform linear CPU resize.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        return ResizeBilinearCornerAligned(source.GetPixels32(0), source.width, source.height, dstW, dstH);
    }
}
#endif
