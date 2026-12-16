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
///   S1 = float(S1 + DeltaSeconds)                                        (per sway invocation)
///   if (S1 &gt; F) { S1 = 0; S0 = −S0; S2 = 0.5·M·(appSRand() − 0.5) }   [I] condition and S2
///
/// Phase advance uses <b>seconds</b> (<c>GameEngine.FWind.DeltaSeconds</c> in
/// decompiled <c>Engine.u</c>; retail <c>Engine.dll</c> is Themida-packed — see
/// <c>Docs/interlude-ref/world/staticmesh-sway-fwind.md</c>). The old <c>0.05</c> constant matched
/// one 20 Hz frame step in Clayton’s notes, not a fixed rate independent of time.
///
/// [I] = target rotator, flip/jitter — still inferred (binary not disassembled). Only
/// <c>FWind.Direction</c> feeds this path; Speed, Accel, Force and LifeTime do not.
/// </summary>
public static class L2StaticMeshSwayStep
{
    /// <summary>FRotator units per degree, 65536/360 = 182.0444 (MaxSwayAngle is in degrees).</summary>
    public const double RotatorUnitsPerDegree = 65536.0 / 360.0;

    /// <summary>
    /// Legacy Clayton increment per sway call at ~20 Hz; kept for tests that simulate discrete
    /// invocations with a fixed step (see <see cref="TreeWindSwayEditModeTests"/>).
    /// </summary>
    public const float LegacyInvocationDeltaSeconds = 0.05f;

    /// <summary>Per-actor sway state (S0 side, S1 phase, S2 yaw jitter). Zero = never swayed.</summary>
    public struct State
    {
        public float S0;
        public float S1;
        public float S2;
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
        if (state.S0 == 0f)
        {
            state.S0 = rand() < 0.5f ? 1f : -1f;
            state.S1 = 0f;
            state.S2 = 0f;
        }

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
        // [I] target rotator, after Clayton. The yaw target is formed as a relative offset, not as
        // `(int)(orig.y + S2·mk)`: integer truncation of a sum depends on which turn the dump
        // happened to write (0 and 65536 truncate a negative fraction differently), so the arc
        // below would start from a value off by one. Offsetting trivially is also what the
        // reference says: R.Yaw = Orig.Yaw + S2·M·K.
        var target = new Vector3Int(
            (int)(vx * mk),
            orig.y + (int)(state.S2 * mk),
            (int)(vy * mk));

        float s = (float)Math.Sin(Math.PI * state.S1 / frequency);
        // Rotators are angles, so the step from Orig to R is the shortest arc on each axis, not an
        // arithmetic difference: Orig and Orig ± 65536 are the same pose and must stay that way.
        var result = new Vector3Int(
            orig.x + (int)(ShortestArc(orig.x, target.x) * s),
            orig.y + (int)(ShortestArc(orig.y, target.y) * s),
            orig.z + (int)(ShortestArc(orig.z, target.z) * s));

        state.S1 += deltaSeconds;
        // [I] half-wave switch and S2 jitter, after Clayton.
        if (state.S1 > frequency)
        {
            state.S1 = 0f;
            state.S0 = -state.S0;
            state.S2 = 0.5f * maxSwayAngle * (rand() - 0.5f);
        }

        return result;
    }

    /// <summary>UE rotator to the Unity rotation the map builder uses (L2Ue2ActorXform).</summary>
    public static Quaternion ToUnity(Vector3Int ueRotator) =>
        Quaternion.Euler(VectorUtils.ConvertRotToUnity(new Vector3(ueRotator.x, ueRotator.y, ueRotator.z)));
}
