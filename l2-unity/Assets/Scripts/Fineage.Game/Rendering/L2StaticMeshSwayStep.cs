using System;
using UnityEngine;

/// <summary>
/// One call of the native <c>FWind::Sway</c> (Engine.dll 0x10588960), the only sway path of the
/// original client. <c>RenderStaticMesh</c> calls it for an actor whose <c>UStaticMesh.bSwayObject</c>
/// is set, then rebuilds the actor matrix from the returned rotator: the whole actor (bark and
/// leaves, one transform) turns around its pivot. There is no vertex displacement.
///
/// Reference: Clayton's reverse engineering (claytonhmagalhaess/l2unity, WindSway.cs + Ghidra
/// FUN_10588960), reviewed against the GPT check of 2026-12-07. Rotators are UE ints
/// (x = Pitch, y = Yaw, z = Roll, 65536 per turn).
///
///   first call:  S0 = appSRand() &lt; 0.5 ? +1 : -1; S1 = S2 = 0
///   V = Normalize((Wind.Direction.Rotation() + Orig).Vector()) * S0
///   R = (ftol(V.X·M·K), ftol(Orig.Yaw + S2·M·K), ftol(V.Y·M·K))       [I] target
///   Rotation = Orig + (R − Orig) · sin(π·S1 / F)                       (FRotator ints, truncated)
///   S1 += Δseconds · <see cref="UnitsPerSecond"/> per invocation        (Fineage #2348)
///   if (S1 &gt; F) fold phase mod F; odd half-waves flip S0            [I] condition and S2
///
/// Clayton (<c>WindSway.cs</c>) documents <c>S1 += 0.05</c> per drawn frame; pre-#2348 Fineage
/// <c>dev</c> advanced <c>0.05</c> sixty times per second via a fixed Hz clock. #2348 keeps that
/// phase rate (<see cref="UnitsPerSecond"/> = 3 S1 units/s) in wall-clock seconds so motion does
/// not depend on Unity fps, without re-simulating missed ticks in a loop. Retail binary not
/// disassembled — see <c>Docs/interlude-ref/world/staticmesh-sway-fwind.md</c>.
///
/// [I] = target rotator, flip/jitter — inferred (binary not disassembled). Only
/// <c>FWind.Direction</c> feeds this path; Speed, Accel, Force and LifeTime do not.
/// </summary>
public static class L2StaticMeshSwayStep
{
    /// <summary>FRotator units per degree, 65536/360 = 182.0444 (MaxSwayAngle is in degrees).</summary>
    public const double RotatorUnitsPerDegree = 65536.0 / 360.0;

    /// <summary>Phase advance per sway call on pre-#2348 <c>dev</c> at 60 Hz (Clayton / fixed clock).</summary>
    public const float StepPerReferenceFrame = 0.05f;

    /// <summary>Nominal rendered frames per second for the reference clock above.</summary>
    public const float ReferenceFrameRate = 60f;

    /// <summary>S1 units per wall-clock second: <see cref="StepPerReferenceFrame"/> × <see cref="ReferenceFrameRate"/>.</summary>
    public const float UnitsPerSecond = StepPerReferenceFrame * ReferenceFrameRate;

    /// <summary>Per-actor sway state (S0 side, S1 phase, S2 yaw jitter). Zero = never swayed.</summary>
    public struct State
    {
        public float S0;
        public float S1;
        public float S2;
        /// <summary>Integrated wall time for phase (<see cref="UnitsPerSecond"/>); double avoids fps subdivision drift (#2348).</summary>
        public double ElapsedSeconds;
    }

    /// <summary>Rotator units in one full turn: UE rotators are <c>int</c> with 65536 per circle.</summary>
    public const int RotatorUnitsPerTurn = 65536;

    /// <summary>Half a turn, the largest distance the shortest arc can pick.</summary>
    public const int HalfTurn = RotatorUnitsPerTurn / 2;

    /// <summary>
    /// Signed angular distance from <paramref name="from"/> to <paramref name="to"/> in rotator
    /// units, always in <c>[-32768, 32767]</c>.
    ///
    /// A plain subtraction is not a distance between rotators: 0 and 65536 are the same angle, so
    /// <c>to - from</c> would report a full turn where the two poses coincide. That matters here
    /// because <see cref="Step"/> interpolates from the dumped <c>Orig</c> to an absolute target:
    /// with a seeded random side, a dump written one turn away swung a prop ~148° instead of 0.5°
    /// (#2066). Reducing the difference to the shortest arc makes the written form of the angle
    /// irrelevant.
    /// </summary>
    public static int ShortestArc(int from, int to)
    {
        int delta = (to - from + HalfTurn) % RotatorUnitsPerTurn;
        if (delta < 0)
            delta += RotatorUnitsPerTurn;
        return delta - HalfTurn;
    }

    /// <summary>UE <c>FVector::Rotation()</c>: yaw/pitch from a direction, roll 0.</summary>
    public static Vector3Int DirectionRotation(Vector3 ueDirection)
    {
        double x = ueDirection.x, y = ueDirection.y, z = ueDirection.z;
        const double scale = 65535.0 / (2.0 * Math.PI); // MAXWORD / 2π, as UE2 FVector::Rotation
        int yaw = (int)Math.Round(Math.Atan2(y, x) * scale);
        int pitch = (int)Math.Round(Math.Atan2(z, Math.Sqrt(x * x + y * y)) * scale);
        return new Vector3Int(pitch, yaw, 0);
    }

    /// <summary>One FWind::Sway call. Returns the rotator to draw the actor with.</summary>
    public static Vector3Int Step(
        Vector3Int orig,
        Vector3Int windRotation,
        ref State state,
        float frequency,
        float maxSwayAngle,
        float deltaSeconds,
        Func<float> rand)
    {
        ValidateFrequency(frequency);
        ValidateMaxSwayAngle(maxSwayAngle);
        ValidateDeltaSeconds(deltaSeconds);

        if (state.S0 == 0f)
        {
            state.S0 = rand() < 0.5f ? 1f : -1f;
            state.S1 = 0f;
            state.S2 = 0f;
            state.ElapsedSeconds = 0d;
        }

        double frequencyD = frequency;

        // Pose at phase now (same order as retail: sin before advancing this frame’s seconds).
        double phaseBefore = state.ElapsedSeconds * UnitsPerSecond;
        int halfWavesBefore = (int)(phaseBefore / frequencyD);
        state.S1 = (float)(phaseBefore - halfWavesBefore * frequencyD);
        Vector3Int result = InterpolateSway(orig, windRotation, ref state, frequency, maxSwayAngle);

        // O(1) fold: ElapsedSeconds + rate matches repeated S1 += deltaSeconds * UnitsPerSecond across subdivisions.
        state.ElapsedSeconds += deltaSeconds;
        double phaseAfter = state.ElapsedSeconds * UnitsPerSecond;
        int flips = (int)(phaseAfter / frequencyD);
        state.S1 = (float)(phaseAfter - flips * frequencyD);
        int halfWavesCrossed = flips - halfWavesBefore;
        if (halfWavesCrossed > 0)
        {
            if ((halfWavesCrossed & 1) != 0)
                state.S0 = -state.S0;
            state.S2 = 0.5f * maxSwayAngle * (rand() - 0.5f);
        }

        return result;
    }

    static void ValidateFrequency(float frequency)
    {
        if (!(frequency > 0f) || float.IsInfinity(frequency))
            throw new ArgumentOutOfRangeException(nameof(frequency));
    }

    static void ValidateMaxSwayAngle(float maxSwayAngle)
    {
        if (!(maxSwayAngle >= 0f) || float.IsInfinity(maxSwayAngle))
            throw new ArgumentOutOfRangeException(nameof(maxSwayAngle));
    }

    static void ValidateDeltaSeconds(float deltaSeconds)
    {
        if (!(deltaSeconds >= 0f) || float.IsInfinity(deltaSeconds))
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
    }

    static Vector3Int InterpolateSway(
        Vector3Int orig,
        Vector3Int windRotation,
        ref State state,
        float frequency,
        float maxSwayAngle)
    {
        const double toRadians = Math.PI * 2.0 / 65536.0;
        double pitch = (windRotation.x + orig.x) * toRadians;
        double yaw = (windRotation.y + orig.y) * toRadians;
        double vx = Math.Cos(pitch) * Math.Cos(yaw);
        double vy = Math.Cos(pitch) * Math.Sin(yaw);
        double vz = Math.Sin(pitch);
        double n = Math.Sqrt(vx * vx + vy * vy + vz * vz);
        vx = vx / n * state.S0;
        vy = vy / n * state.S0;

        double mk = maxSwayAngle * RotatorUnitsPerDegree;
        var target = new Vector3Int(
            (int)(vx * mk),
            orig.y + (int)(state.S2 * mk),
            (int)(vy * mk));

        float s = (float)Math.Sin(Math.PI * state.S1 / frequency);
        return new Vector3Int(
            orig.x + (int)(ShortestArc(orig.x, target.x) * s),
            orig.y + (int)(ShortestArc(orig.y, target.y) * s),
            orig.z + (int)(ShortestArc(orig.z, target.z) * s));
    }

    /// <summary>UE rotator to the Unity rotation the map builder uses (L2Ue2ActorXform).</summary>
    public static Quaternion ToUnity(Vector3Int ueRotator) =>
        Quaternion.Euler(VectorUtils.ConvertRotToUnity(new Vector3(ueRotator.x, ueRotator.y, ueRotator.z)));
}