using UnityEngine;

/// <summary>
/// Compass dial math for <c>RadarContainerWnd</c>: perspective squash, camera-heading rotation,
/// and rim placement on the elliptical disc (Interlude <c>LineageDecos.ukx</c> radar parts).
/// </summary>
public static class QuestRadarOrientation
{
    /// <summary>
    /// Vertical scale of the 100×100 disc quads. The retail client projects flat XY quads with a
    /// tilted view so the metal ring reads as an ellipse; UITK approximates that with uniform Y squash.
    /// </summary>
    public const float DiscVerticalScale = 0.58f;

    /// <summary>
    /// Camera forward on the L2 horizontal plane, in radians. Matches quest target bearing:
    /// <c>Atan2(ΔL2.x, ΔL2.y)</c> with map axes <see cref="L2MapCoordinates"/> (L2 +Y = north = Unity +X).
    /// </summary>
    public static float CameraForwardAngleRad(Vector3 cameraForward)
    {
        cameraForward.y = 0f;
        if (cameraForward.sqrMagnitude < 1e-6f)
            return 0f;
        Vector3 fwd = cameraForward.normalized;
        return Mathf.Atan2(fwd.z, fwd.x);
    }

    /// <summary>Bearing from the player to a map point, same convention as <see cref="CameraForwardAngleRad"/>.</summary>
    public static float TargetBearingRad(float fromL2X, float fromL2Y, float toL2X, float toL2Y)
    {
        return Mathf.Atan2(toL2X - fromL2X, toL2Y - fromL2Y);
    }

    /// <summary>
    /// UITK Z rotation for the dial so world north stays on the rim as the orbit camera yaws
    /// (Interlude rotates the disc, not a screen-fixed N).
    /// </summary>
    public static float DialRotationDegrees(float cameraForwardAngleRad) =>
        -cameraForwardAngleRad * Mathf.Rad2Deg;

    /// <summary>Quest heading arrow rotation inside the already-rotated dial.</summary>
    public static float TargetArrowRotationDegrees(float targetBearingRad, float cameraForwardAngleRad)
    {
        float relative = targetBearingRad - cameraForwardAngleRad;
        return -relative * Mathf.Rad2Deg;
    }

    /// <summary>North mark at the top of the elliptical rim (bearing 0).</summary>
    public static void NorthMarkRect(float containerPx, out float left, out float top, out float sizePx)
    {
        RimBlipRect(containerPx, 0f, 1f, QuestRadarLayout.NorthPx, out left, out top);
        sizePx = QuestRadarLayout.NorthPx;
    }

    /// <summary>
    /// Positions a rim blip on the squashed disc. <paramref name="radiusFraction"/> is 0..1 along
    /// <see cref="QuestRadarLayout.RimRadiusPx"/>.
    /// </summary>
    public static void RimBlipRect(
        float containerPx,
        float bearingRad,
        float radiusFraction,
        float partSizePx,
        out float left,
        out float top)
    {
        EllipticalRimOffset(bearingRad, QuestRadarLayout.RimRadiusPx * Mathf.Clamp01(radiusFraction),
            out float offsetX, out float offsetY);
        float center = containerPx * 0.5f;
        float half = partSizePx * 0.5f;
        left = center + offsetX - half;
        top = center + offsetY - half;
    }

    /// <summary>Offset from the compass centre to a point on the elliptical rim.</summary>
    public static void EllipticalRimOffset(float bearingRad, float rimRadiusPx, out float offsetX, out float offsetY)
    {
        offsetX = Mathf.Sin(bearingRad) * rimRadiusPx;
        offsetY = -Mathf.Cos(bearingRad) * rimRadiusPx * DiscVerticalScale;
    }
}