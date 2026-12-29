#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pure-CPU linear resizers for terrain <see cref="Texture2DArray"/> slices (no GPU/sRGB Graphics.Blit).
/// <list type="bullet">
/// <item><see cref="ResizeMode.MaskCornerAlignedClamped"/> (for <c>_Splatmaps</c>): corner-aligned
///   bilinear with clamped edges matching <c>L2_TerrainSplatUv</c>
///   (<c>srcX = min(x * srcW / dstW, srcW - 1)</c>, V-flip Y, clamped edges).</item>
/// <item><see cref="ResizeMode.DiffuseCenterAlignedWrapped"/> (for <c>_Layers</c>): center-aligned
///   with repeating/wrapped edges when enlarging, and exact box/area averaging when shrinking so
///   1-pixel details are preserved instead of dropped.</item>
/// </list>
/// Mask resize matches <c>L2_TerrainSplatUv</c> texel-space V-flip (scale then flip Y) in Unity bottom-up row order.
/// </summary>
public static class L2TerrainMaskResizer
{
    public enum ResizeMode
    {
        MaskCornerAlignedClamped,
        DiffuseCenterAlignedWrapped,
    }

    public static Color32[] ResizeBilinearCornerAligned(Color32[] src, int srcW, int srcH, int dstW, int dstH)
    {
        ValidateArgs(src, srcW, srcH, dstW, dstH);

        if (srcW == dstW && srcH == dstH)
        {
            var copy = new Color32[srcW * srcH];
            Array.Copy(src, copy, copy.Length);
            return copy;
        }

        var dst = new Color32[dstW * dstH];
        int maxSrcX = srcW - 1;
        int maxSrcY = srcH - 1;
        bool wholeRatioX = dstW >= srcW && dstW % srcW == 0;
        bool wholeRatioY = dstH >= srcH && dstH % srcH == 0;
        int kx = wholeRatioX ? dstW / srcW : 0;
        int ky = wholeRatioY ? dstH / srcH : 0;

        for (int y = 0; y < dstH; y++)
        {
            double sy = (srcH - 1) - (double)(dstH - 1 - y) * srcH / dstH;
            sy = Math.Min(Math.Max(sy, 0.0), maxSrcY);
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
                if (wholeRatioX && wholeRatioY && x >= (srcW - 1) * kx)
                {
                    int padSrcY = Math.Min(y / ky, maxSrcY);
                    dst[dstRow + x] = src[padSrcY * srcW + maxSrcX];
                    continue;
                }

                if (wholeRatioY && y < ky)
                {
                    int padSrcX = wholeRatioX ? Math.Min(x / kx, maxSrcX) : maxSrcX;
                    dst[dstRow + x] = src[padSrcX];
                    continue;
                }

                // Grid-aligned with L2_TerrainSplatUv: texel dst = grid * maskDst / sheet => src = dst * srcW / dstW.
                double sx = Math.Min(Math.Max((double)x * srcW / dstW, 0.0), maxSrcX);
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

    /// <summary>
    /// Resizes a repeating diffuse texture in linear space:
    /// - Axes that shrink (<c>dst &lt; src</c>) use exact box/area averaging over each destination
    ///   texel's source footprint so thin features (e.g. 1-pixel stripes) are averaged rather than dropped.
    /// - Axes that enlarge or stay equal (<c>dst &gt;= src</c>) use center-aligned bilinear filtering
    ///   with wrapped (repeating) edges so tiling seams blend smoothly.
    /// </summary>
    public static Color32[] ResizeDiffuseCenterAlignedWrapped(Color32[] src, int srcW, int srcH, int dstW, int dstH)
    {
        ValidateArgs(src, srcW, srcH, dstW, dstH);

        if (srcW == dstW && srcH == dstH)
        {
            var copy = new Color32[srcW * srcH];
            Array.Copy(src, copy, copy.Length);
            return copy;
        }

        var xTaps = BuildDiffuseAxisTaps(srcW, dstW);
        var yTaps = BuildDiffuseAxisTaps(srcH, dstH);

        var dst = new Color32[dstW * dstH];
        for (int y = 0; y < dstH; y++)
        {
            var yt = yTaps[y];
            int dstRow = y * dstW;
            for (int x = 0; x < dstW; x++)
            {
                var xt = xTaps[x];
                double r = 0.0, g = 0.0, b = 0.0, a = 0.0;
                for (int iy = 0; iy < yt.Length; iy++)
                {
                    int srcRow = yt[iy].Index * srcW;
                    double wy = yt[iy].Weight;
                    for (int ix = 0; ix < xt.Length; ix++)
                    {
                        double w = wy * xt[ix].Weight;
                        Color32 c = src[srcRow + xt[ix].Index];
                        r += c.r * w;
                        g += c.g * w;
                        b += c.b * w;
                        a += c.a * w;
                    }
                }
                dst[dstRow + x] = new Color32(
                    (byte)Math.Clamp((int)Math.Round(r), 0, 255),
                    (byte)Math.Clamp((int)Math.Round(g), 0, 255),
                    (byte)Math.Clamp((int)Math.Round(b), 0, 255),
                    (byte)Math.Clamp((int)Math.Round(a), 0, 255));
            }
        }
        return dst;
    }

    public static Color32[] ResizeTextureCornerAligned(Texture2D source, int dstW, int dstH)
    {
        return ResizeTexture(source, dstW, dstH, ResizeMode.MaskCornerAlignedClamped);
    }

    public static Color32[] ResizeTexture(Texture2D source, int dstW, int dstH, ResizeMode mode)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));
        if (!source.isReadable)
        {
            string msg = "[Interlude terrain] Texture '" + source.name + "' is not CPU-readable; cannot perform linear CPU resize.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        Color32[] pixels = source.GetPixels32(0);
        return mode == ResizeMode.MaskCornerAlignedClamped
            ? ResizeBilinearCornerAligned(pixels, source.width, source.height, dstW, dstH)
            : ResizeDiffuseCenterAlignedWrapped(pixels, source.width, source.height, dstW, dstH);
    }

    private readonly struct AxisTap
    {
        public readonly int Index;
        public readonly double Weight;
        public AxisTap(int index, double weight) { Index = index; Weight = weight; }
    }

    private static int WrapIndex(int idx, int size)
    {
        int m = idx % size;
        return m < 0 ? m + size : m;
    }

    private static AxisTap[][] BuildDiffuseAxisTaps(int srcN, int dstN)
    {
        var table = new AxisTap[dstN][];
        if (dstN < srcN)
        {
            // Shrinking: exact box/area average over [d * srcN / dstN, (d + 1) * srcN / dstN).
            double span = (double)srcN / dstN;
            var buf = new List<AxisTap>(4);
            for (int d = 0; d < dstN; d++)
            {
                buf.Clear();
                double start = d * span;
                double end = (d + 1) * span;
                int first = (int)Math.Floor(start);
                int last = (int)Math.Ceiling(end) - 1;
                double invSpan = 1.0 / span;
                for (int i = first; i <= last; i++)
                {
                    double lo = Math.Max(start, i);
                    double hi = Math.Min(end, i + 1.0);
                    double overlap = hi - lo;
                    if (overlap > 1e-12)
                        buf.Add(new AxisTap(WrapIndex(i, srcN), overlap * invSpan));
                }
                table[d] = buf.ToArray();
            }
        }
        else
        {
            // Enlarging or 1:1: center-aligned bilinear with wrapped (repeating) edges.
            for (int d = 0; d < dstN; d++)
            {
                double s = (d + 0.5) * srcN / dstN - 0.5;
                int i0 = (int)Math.Floor(s);
                double frac = s - i0;
                int w0 = WrapIndex(i0, srcN);
                int w1 = WrapIndex(i0 + 1, srcN);
                if (w0 == w1 || frac <= 1e-12)
                    table[d] = new[] { new AxisTap(w0, 1.0) };
                else if (frac >= 1.0 - 1e-12)
                    table[d] = new[] { new AxisTap(w1, 1.0) };
                else
                    table[d] = new[] { new AxisTap(w0, 1.0 - frac), new AxisTap(w1, frac) };
            }
        }
        return table;
    }

    private static void ValidateArgs(Color32[] src, int srcW, int srcH, int dstW, int dstH)
    {
        if (src == null)
            throw new ArgumentNullException(nameof(src));
        if (srcW <= 0 || srcH <= 0)
            throw new ArgumentOutOfRangeException(nameof(srcW), "source dimensions must be positive");
        if (dstW <= 0 || dstH <= 0)
            throw new ArgumentOutOfRangeException(nameof(dstW), "destination dimensions must be positive");
        if (src.Length < srcW * srcH)
            throw new ArgumentException("source pixel buffer is smaller than srcW * srcH", nameof(src));
    }
}
#endif
