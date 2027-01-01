using UnityEngine;

/// <summary>
/// Shared tooltip placement: prefer above the anchor, flip below when clipped, clamp inside the viewport.
/// </summary>
public static class TooltipViewportLayout
{
    public const float DefaultGapPx = 4f;
    public const float DefaultAnchorHeightPx = 32f;

    public static Vector2 ComputePosition(
        Rect targetBounds,
        Vector2 tooltipSize,
        Rect viewportBounds,
        float gap = DefaultGapPx,
        float anchorHeight = DefaultAnchorHeightPx)
    {
        float x = targetBounds.xMin;
        float maxX = Mathf.Max(viewportBounds.xMin, viewportBounds.xMax - tooltipSize.x);
        x = Mathf.Clamp(x, viewportBounds.xMin, maxX);

        float y = targetBounds.yMin - tooltipSize.y - gap;
        if (y < viewportBounds.yMin)
            y = targetBounds.yMax + gap;

        float maxY = Mathf.Max(viewportBounds.yMin, viewportBounds.yMax - tooltipSize.y);
        y = Mathf.Clamp(y, viewportBounds.yMin, maxY);

        return new Vector2(x, y);
    }

    public static bool RectsOverlap(Rect a, Rect b, float epsilon = 0.5f)
    {
        return a.xMin < b.xMax - epsilon
               && a.xMax > b.xMin + epsilon
               && a.yMin < b.yMax - epsilon
               && a.yMax > b.yMin + epsilon;
    }
}