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

    public const float CatchUpDivisor = 6f;
    public const float CatchUpSpeedUuPerSec = 50f;

    /// <summary>Desired zoom offset change per one normalized mouse wheel notch.</summary>
    public const float WheelStepUu = 50f;

    /// <summary>Windows / Input System classic wheel notch magnitude.</summary>
    public const float WheelDeltaPerNotch = 120f;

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

    /// <summary>
    /// Normalizes raw <c>&lt;Mouse&gt;/scroll/y</c> to ~±1 per discrete wheel tick while preserving
    /// proportional deltas for trackpads and macOS wheels (±1..±12).
    /// </summary>
    public static float NormalizeScrollDelta(float rawScrollY)
    {
        if (Mathf.Approximately(rawScrollY, 0f))
            return 0f;

        float abs = Mathf.Abs(rawScrollY);
        float sign = Mathf.Sign(rawScrollY);
        if (abs >= WheelDeltaPerNotch * 0.5f)
            return sign * Mathf.Round(abs / WheelDeltaPerNotch);

        return rawScrollY / WheelDeltaPerNotch;
    }

    /// <summary>Interlude catch-up: (desired − current) / 6 × 50 UU/s with 50 UU/s minimum step, no overshoot.</summary>
    public static float AdvanceCatchUpUu(float currentUu, float desiredUu, float deltaTime)
    {
        if (Mathf.Approximately(currentUu, desiredUu))
            return desiredUu;

        float temp = desiredUu - currentUu;
        float step;
        if (temp < -CatchUpDivisor)
            step = -CatchUpSpeedUuPerSec * deltaTime;
        else if (temp > CatchUpDivisor)
            step = CatchUpSpeedUuPerSec * deltaTime;
        else
            step = temp / CatchUpDivisor * CatchUpSpeedUuPerSec * deltaTime;

        if (temp > 0f && step > temp)
            step = temp;
        if (temp < 0f && step < temp)
            step = temp;

        return currentUu + step;
    }

    /// <summary>Zoom input over gameplay UI: zero when the pointer is over UI.</summary>
    public static float ResolveZoomAxis(float rawScrollY, bool mouseOverUi)
    {
        if (mouseOverUi)
            return 0f;
        return NormalizeScrollDelta(rawScrollY);
    }
}