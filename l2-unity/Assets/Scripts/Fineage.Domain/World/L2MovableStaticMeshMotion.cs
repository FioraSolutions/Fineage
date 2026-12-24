using System;

/// <summary>
/// Placeholder swing model (NOT shipped at runtime). Interlude stores
/// <c>L2RotatorRate</c>/<c>L2RotatorMax</c>/<c>L2AccelRatio</c> on <c>MovableStaticMeshActor</c>,
/// but <c>AMovableStaticMeshActor::Tick</c> lives in packed <c>Engine.dll</c> and is not in this
/// repo. Fields are preserved in L2MS archives until native motion is verified.
/// </summary>
public static class L2MovableStaticMeshMotion
{
    public const int RotatorUnitsPerTurn = 65536;

    public static bool HasMotion(L2UeRotatorInt rate, L2UeRotatorInt max) =>
        AxisActive(rate.Pitch, max.Pitch)
        || AxisActive(rate.Yaw, max.Yaw)
        || AxisActive(rate.Roll, max.Roll);

    static bool AxisActive(int rate, int max) => rate != 0 && max != 0;

    /// <summary>Rotation offset in UE rotator units at <paramref name="timeSeconds"/>.</summary>
    public static L2UeRotatorInt OffsetAt(
        double timeSeconds,
        L2UeRotatorInt rate,
        L2UeRotatorInt max,
        L2RotatorTime accel,
        double phaseOffsetSeconds = 0d)
    {
        double t = timeSeconds + phaseOffsetSeconds;
        return new L2UeRotatorInt
        {
            Pitch = AxisOffset(t, rate.Pitch, max.Pitch, PositiveTime(accel.PitchTime)),
            Yaw = AxisOffset(t, rate.Yaw, max.Yaw, PositiveTime(accel.YawTime)),
            Roll = AxisOffset(t, rate.Roll, max.Roll, PositiveTime(accel.RollTime)),
        };
    }

    static float PositiveTime(float value) => value > 0f ? value : 1f;

    static int AxisOffset(double timeSeconds, int rate, int max, float accelTime)
    {
        if (!AxisActive(rate, max))
            return 0;

        int absMax = Math.Abs(max);
        int absRate = Math.Abs(rate);
        double period = 2d * absMax / absRate * accelTime;
        if (period < 1e-9)
            return 0;

        double s = Math.Sin(2d * Math.PI * timeSeconds / period);
        int offset = (int)Math.Round(max * s);
        if (offset > absMax)
            offset = absMax;
        else if (offset < -absMax)
            offset = -absMax;
        return offset;
    }
}