using UnityEngine;

/// <summary>
/// Compass dial math for <c>RadarContainerWnd</c>: perspective squash, camera-pitch tilt,
/// camera-heading rotation, and rim placement on the elliptical disc (Interlude
/// <c>LineageDecos.ukx</c> radar parts).
/// </summary>
public static class QuestRadarOrientation
{
    /// <summary>
    /// Default Interlude camera pitch in degrees (UE2 rotator -2700 / 65536 * 360 = 14.831543°).
    /// Matches <c>CameraController.L2PitchDegrees</c>.
    /// </summary>
    public const float DefaultCameraPitchDegrees = 2700f * 360f / 65536f;

    /// <summary>
    /// Vertical scale of the 100×100 disc quads at the default Interlude camera pitch. The retail
    /// client projects flat XY quads with a tilted view so the metal ring reads as an ellipse;
    /// UITK approximates that with Y squash.
    /// </summary>
    public const float DiscVerticalScale = 0.58f;

    /// <summary>Minimum elliptical Y-scale when the camera looks nearly horizontally or upward.</summary>
    public const float MinDiscVerticalScale = 0.42f;

    /// <summary>Maximum elliptical Y-scale when the camera looks steeply downward.</summary>
    public const float MaxDiscVerticalScale = 0.94f;

    /// <summary>
    /// Camera downward pitch angle in degrees from a 3D forward vector (positive = looking down).
    /// Returns <see cref="DefaultCameraPitchDegrees"/> if the vector is degenerate.
    /// </summary>
    public static float CameraPitchDegrees(Vector3 cameraForward)
    {
        if (cameraForward.sqrMagnitude < 1e-6f)
            return DefaultCameraPitchDegrees;
        Vector3 fwd = cameraForward.normalized;
        return Mathf.Asin(Mathf.Clamp(-fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// Elliptical Y-scale of the radar disc for a given camera downward pitch angle.
    /// Evaluates to <see cref="DiscVerticalScale"/> at <see cref="DefaultCameraPitchDegrees"/>
    /// and smoothly flattens/opens the ellipse as the player tilts the camera up or down.
    /// </summary>
    public static float DiscVerticalScaleForPitch(float cameraPitchDegrees)
    {
        float baseElevationDeg = Mathf.Asin(DiscVerticalScale) * Mathf.Rad2Deg - DefaultCameraPitchDegrees;
        float effectiveDeg = Mathf.Clamp(cameraPitchDegrees + baseElevationDeg, 0f, 90f);
        float scale = Mathf.Sin(effectiveDeg * Mathf.Deg2Rad);
        return Mathf.Clamp(scale, MinDiscVerticalScale, MaxDiscVerticalScale);
    }

    /// <summary>
    /// Camera forward on the L2 horizontal plane, in radians. Matches quest target bearing:
    /// <c>Atan2(ΔL2.x, -ΔL2.y)</c> with map axes <see cref="L2MapCoordinates"/>
    /// (L2 -Y = north = Unity -X, L2 +X = east = Unity +Z).
    /// </summary>
    public static float CameraForwardAngleRad(Vector3 cameraForward)
    {
        cameraForward.y = 0f;
        if (cameraForward.sqrMagnitude < 1e-6f)
            return 0f;
        Vector3 fwd = cameraForward.normalized;
        return Mathf.Atan2(fwd.z, -fwd.x);
    }

    /// <summary>Bearing from the player to a map point, same convention as <see cref="CameraForwardAngleRad"/>.</summary>
    public static float TargetBearingRad(float fromL2X, float fromL2Y, float toL2X, float toL2Y)
    {
        return Mathf.Atan2(toL2X - fromL2X, fromL2Y - toL2Y);
    }

    /// <summary>
    /// UITK Z rotation for the dial so world north stays on the rim as the orbit camera yaws
    /// (Interlude rotates the disc, not a screen-fixed N).
    /// </summary>
    public static float DialRotationDegrees(float cameraForwardAngleRad) =>
        -cameraForwardAngleRad * Mathf.Rad2Deg;

    /// <summary>
    /// <c>radar_arrow</c> is the player's heading arrow: the texture points up and the radar is drawn
    /// heading-up, so the arrow keeps Z rotation 0 regardless of camera yaw or quest direction.
    /// </summary>
    public const float HeadingArrowRotationDegrees = 0f;

    /// <summary>Distance fraction (0..1 of the rim radius) for the quest blip; targets past radar range clamp to the rim.</summary>
    public static float QuestBlipRadiusFraction(float planarUu, float radarRadiusUu)
    {
        if (radarRadiusUu <= 0f)
            return 1f;
        return Mathf.Clamp01(planarUu / radarRadiusUu);
    }

    /// <summary>
    /// Quest-arrow Z rotation on the tilted disc layer. Applied only to <c>radar_arrow</c> — never added
    /// on top of <see cref="DialRotationDegrees"/> (that rotation belongs on <c>radar_back</c> alone).
    /// </summary>
    public static float TargetArrowRotationDegrees(float targetBearingRad, float cameraForwardAngleRad)
    {
        float relative = targetBearingRad - cameraForwardAngleRad;
        return -relative * Mathf.Rad2Deg;
    }

    /// <summary>
    /// Bearing for the north rim blip drawn on the static compass (no parent rotation): world north
    /// slides around the ellipse as <c>-cameraForward</c>.
    /// </summary>
    public static float NorthRimBearingRad(float cameraForwardAngleRad) => -cameraForwardAngleRad;

    /// <summary>North at world bearing 0 (camera facing north) at the default disc tilt.</summary>
    public static void NorthMarkRect(float containerPx, out float left, out float top, out float sizePx)
    {
        RimBlipRect(containerPx, NorthRimBearingRad(0f), 1f, QuestRadarLayout.NorthPx, DiscVerticalScale,
            out left, out top);
        sizePx = QuestRadarLayout.NorthPx;
    }

    /// <summary>
    /// Positions a rim blip on the squashed disc using the default <see cref="DiscVerticalScale"/>.
    /// <paramref name="radiusFraction"/> is 0..1 along <see cref="QuestRadarLayout.RimRadiusPx"/>.
    /// </summary>
    public static void RimBlipRect(
        float containerPx,
        float bearingRad,
        float radiusFraction,
        float partSizePx,
        out float left,
        out float top)
    {
        RimBlipRect(containerPx, bearingRad, radiusFraction, partSizePx, DiscVerticalScale, out left, out top);
    }

    /// <summary>
    /// Positions a rim blip on the squashed disc for an explicit <paramref name="verticalScale"/>.
    /// <paramref name="radiusFraction"/> is 0..1 along <see cref="QuestRadarLayout.RimRadiusPx"/>.
    /// </summary>
    public static void RimBlipRect(
        float containerPx,
        float bearingRad,
        float radiusFraction,
        float partSizePx,
        float verticalScale,
        out float left,
        out float top)
    {
        EllipticalRimOffset(bearingRad, QuestRadarLayout.RimRadiusPx * Mathf.Clamp01(radiusFraction),
            verticalScale, out float offsetX, out float offsetY);
        float center = containerPx * 0.5f;
        float half = partSizePx * 0.5f;
        left = center + offsetX - half;
        top = center + offsetY - half;
    }

    /// <summary>Offset from the compass centre to a point on the elliptical rim at <see cref="DiscVerticalScale"/>.</summary>
    public static void EllipticalRimOffset(float bearingRad, float rimRadiusPx, out float offsetX, out float offsetY)
    {
        EllipticalRimOffset(bearingRad, rimRadiusPx, DiscVerticalScale, out offsetX, out offsetY);
    }

    /// <summary>Offset from the compass centre to a point on the elliptical rim for an explicit <paramref name="verticalScale"/>.</summary>
    public static void EllipticalRimOffset(
        float bearingRad,
        float rimRadiusPx,
        float verticalScale,
        out float offsetX,
        out float offsetY)
    {
        float clampedScale = Mathf.Clamp(verticalScale, MinDiscVerticalScale, MaxDiscVerticalScale);
        offsetX = Mathf.Sin(bearingRad) * rimRadiusPx;
        offsetY = -Mathf.Cos(bearingRad) * rimRadiusPx * clampedScale;
    }
}
