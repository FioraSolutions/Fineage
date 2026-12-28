using UnityEngine;

/// <summary>
/// Lineage 2 Interlude volume camera zoom (<see cref="LineagePlayerController.CalcVolumeZoomingDistance"/>).
/// Distances are stored as offset UU from base view distance 250 UU; actual view = 250 + offset.
/// </summary>
public static class InterludeCameraZoom
{
    public const float BaseViewDistUu = 250f;
    public const float MinZoomOffsetUu = -200f;
    public const float MaxZoomOffsetUu = 1000f;

    /// <summary>
    /// Zoom offset change per unit of <c>&lt;Mouse&gt;/scroll/y</c>. The scroll value is used as is (no notch
    /// re-normalisation): a macOS wheel gesture measured -47..-158 units (playtest 2026-12-22), so 2.5 UU per unit
    /// moves the camera ~120..400 UU per gesture, 3-6 gestures across the 1200 UU range.
    /// </summary>
    public const float ZoomUuPerScrollUnit = 2.5f;

    public static float ClampOffsetUu(float offsetUu)
    {
        return Mathf.Clamp(offsetUu, MinZoomOffsetUu, MaxZoomOffsetUu);
    }

    public static float ViewDistanceMeters(float zoomOffsetUu, float worldScale)
    {
        float viewUu = BaseViewDistUu + zoomOffsetUu;
        return VectorUtils.ConvertL2UuToMeters(viewUu) * worldScale;
    }

    public static float OffsetUuFromViewDistanceMeters(float viewDistanceMeters, float worldScale)
    {
        if (worldScale <= 0.0001f)
            return 0f;
        float viewUu = viewDistanceMeters / worldScale / VectorUtils.L2UuToUnity;
        return viewUu - BaseViewDistUu;
    }

    /// <summary>Zoom input over gameplay UI: zero when world pointer input is blocked by UI.</summary>
    public static float ResolveZoomAxis(float rawScrollY, bool blocksWorldPointerInput)
    {
        if (blocksWorldPointerInput)
            return 0f;
        return rawScrollY;
    }
}