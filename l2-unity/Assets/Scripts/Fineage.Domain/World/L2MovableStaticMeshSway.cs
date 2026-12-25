using System;
using UnityEngine;

/// <summary>
/// Pure-math approximation of UE2 <c>AMovableStaticMeshActor</c> <c>L2Rotator</c> pendulum sway.
/// Native <c>AMovableStaticMeshActor::Tick</c> lives in <c>Engine.dll</c>; this sinusoidal
/// pendulum approximates <c>L2RotatorRate</c>/<c>L2RotatorMax</c>/<c>L2AccelRatio</c> around the
/// actor's <c>PrePivot</c>.
/// </summary>
public static class L2MovableStaticMeshSway
{
    /// <summary>Golden-ratio conjugate used to spread default phase offsets evenly across a cycle.</summary>
    public const float GoldenRatioConjugate = 0.61803398875f;

    /// <summary>True when at least one axis has non-zero rate and max amplitude.</summary>
    public static bool HasSwayParameters(L2MovableStaticMeshRecord record)
    {
        if (record == null)
            return false;
        return (record.RotatorRate.Pitch != 0 && record.RotatorMax.Pitch != 0)
            || (record.RotatorRate.Yaw != 0 && record.RotatorMax.Yaw != 0)
            || (record.RotatorRate.Roll != 0 && record.RotatorMax.Roll != 0);
    }

    /// <summary>
    /// True when the record has sway parameters AND carries a valid <c>PrePivot</c> (L2MS v2+).
    /// Legacy v1 archives lack <c>PrePivot</c> and must not sway around a zeroed pivot.
    /// </summary>
    public static bool CanSway(L2MovableStaticMeshRecord record) =>
        record != null && record.HasPrePivot && HasSwayParameters(record);

    /// <summary>
    /// Continuous sinusoidal pendulum offset (in UE2 rotator units, 65536 = 360 deg) for one axis.
    /// Positive <paramref name="accelTime"/> scales the half-period smoothly with no threshold jump;
    /// non-positive <paramref name="accelTime"/> defaults to <c>1.0</c>.
    /// The sign of <paramref name="rate"/> sets the initial swing direction.
    /// </summary>
    public static float EvaluateAxis(int rate, int max, float accelTime, float timeSeconds)
    {
        if (rate == 0 || max == 0)
            return 0f;

        double absMax = Math.Abs((double)max);
        double absRate = Math.Abs((double)rate);
        double scale = accelTime > 0f ? accelTime : 1.0;
        double halfPeriod = (absMax / absRate) * scale;
        if (halfPeriod <= 0.0)
            return 0f;

        double omega = (Math.PI * 0.5) / halfPeriod;
        double sign = rate < 0 ? -1.0 : 1.0;
        return (float)(Math.Sin(timeSeconds * omega) * absMax * sign);
    }

    /// <summary>Full sine cycle duration in seconds for one axis, or 0 if inactive.</summary>
    public static float ComputeAxisPeriodSeconds(int rate, int max, float accelTime)
    {
        if (rate == 0 || max == 0)
            return 0f;

        double absMax = Math.Abs((double)max);
        double absRate = Math.Abs((double)rate);
        double scale = accelTime > 0f ? accelTime : 1.0;
        return (float)((absMax / absRate) * scale * 4.0);
    }

    /// <summary>
    /// Deterministic phase offset spread across the primary sway period using
    /// <see cref="GoldenRatioConjugate"/> when the archive has no explicit phase offset.
    /// </summary>
    public static float ComputeDefaultPhaseOffsetSeconds(L2MovableStaticMeshRecord record, int index)
    {
        if (record == null)
            return 0f;
        if (record.PhaseOffsetSeconds != 0f)
            return record.PhaseOffsetSeconds;

        float period = Math.Max(
            ComputeAxisPeriodSeconds(record.RotatorRate.Pitch, record.RotatorMax.Pitch, record.AccelRatio.PitchTime),
            Math.Max(
                ComputeAxisPeriodSeconds(record.RotatorRate.Yaw, record.RotatorMax.Yaw, record.AccelRatio.YawTime),
                ComputeAxisPeriodSeconds(record.RotatorRate.Roll, record.RotatorMax.Roll, record.AccelRatio.RollTime)));
        if (period <= 0f)
            return 0f;

        float frac = (index * GoldenRatioConjugate) % 1f;
        if (frac < 0f)
            frac += 1f;
        return frac * period;
    }

    /// <summary>
    /// Returns the actor's UE2 (Pitch, Yaw, Roll) rotator at <paramref name="timeSeconds"/>.
    /// If <see cref="CanSway"/> is false (including v1 archives without <c>PrePivot</c>),
    /// returns the static base rotation unchanged.
    /// </summary>
    public static Vector3 EvaluateRotationPitchYawRollUu(
        L2MovableStaticMeshRecord record,
        float timeSeconds,
        float phaseOffsetSeconds)
    {
        if (record == null)
            return new Vector3(0f, 0f, 0f);

        Vector3 baseRot = record.HasRotation
            ? record.RotationUu.ToPitchYawRollUu()
            : new Vector3(0f, 0f, 0f);
        if (!CanSway(record))
            return baseRot;

        float t = timeSeconds + phaseOffsetSeconds;
        return new Vector3(
            baseRot.x + EvaluateAxis(record.RotatorRate.Pitch, record.RotatorMax.Pitch, record.AccelRatio.PitchTime, t),
            baseRot.y + EvaluateAxis(record.RotatorRate.Yaw, record.RotatorMax.Yaw, record.AccelRatio.YawTime, t),
            baseRot.z + EvaluateAxis(record.RotatorRate.Roll, record.RotatorMax.Roll, record.AccelRatio.RollTime, t));
    }
}
