using System;
using UnityEngine;

/// <summary>
/// CPU mirror of <c>L2FxFlipbook.hlsl</c> for EditMode parity tests (atlas UV + UE2 random subdivision).
/// </summary>
internal static class L2FxFlipbookCpuReference
{
    public static int FlipbookCellCount(int uSub, int vSub)
    {
        uSub = Math.Max(uSub, 1);
        vSub = Math.Max(vSub, 1);
        return uSub * vSub;
    }

    /// <param name="texInvWidthHeight">xy = (1/width, 1/height) like Unity <c>_MainTex_TexelSize</c>; zero disables inset.</param>
    public static Vector2 FlipbookAtlasUv(
        Vector2 uv01,
        int cellIndex,
        int uSub,
        int vSub,
        Vector2 texInvWidthHeight)
    {
        uSub = Math.Max(uSub, 1);
        vSub = Math.Max(vSub, 1);
        int tiles = uSub * vSub;
        cellIndex = Mathf.Clamp(cellIndex, 0, tiles - 1);
        float du = 1f / uSub;
        float dv = 1f / vSub;
        int u = cellIndex / vSub;
        int v = (vSub - 1) - (cellIndex % vSub);
        Vector2 cellSize = new Vector2(du, dv);
        Vector2 origin = new Vector2(u * du, v * dv);
        Vector2 minUv = origin;
        Vector2 maxUv = origin + cellSize;
        if (texInvWidthHeight.x > 0f && texInvWidthHeight.y > 0f)
        {
            Vector2 halfTexel = 0.5f * texInvWidthHeight;
            minUv += halfTexel;
            maxUv -= halfTexel;
        }

        float tx = Mathf.Clamp01(uv01.x);
        float ty = Mathf.Clamp01(uv01.y);
        return new Vector2(
            Mathf.Lerp(minUv.x, maxUv.x, tx),
            Mathf.Lerp(minUv.y, maxUv.y, ty));
    }

    public static int RandomSubdivisionFrameExclusive(
        int frameStart,
        int frameEnd,
        int uSub,
        int vSub)
    {
        int tiles = FlipbookCellCount(uSub, vSub);
        if (frameEnd == 0)
            return tiles <= 1 ? 0 : 0;

        int span = frameEnd - frameStart;
        if (span <= 0)
            return Mathf.Clamp(frameStart, 0, tiles - 1);
        if (span == 1)
            return Mathf.Clamp(frameEnd, 0, tiles - 1);

        return Mathf.Clamp(frameStart, frameStart, frameEnd - 1);
    }

    public static int FrameIndexTimedAdjacent(int subStart, int subEnd)
    {
        if (subEnd < subStart)
            return subStart;
        if (subEnd == subStart + 1)
            return subEnd;
        return subStart;
    }
}