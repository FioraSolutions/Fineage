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
///   S1 = float(S1 + 0.05)
///   if (S1 &gt; F) { S1 = 0; S0 = −S0; S2 = 0.5·M·(appSRand() − 0.5) }   [I] condition and S2
///
/// [I] = inferred, not proven from the binary (the Ghidra compare reads differently; the
/// decompile also has a <c>param_2 &lt;= 0</c> branch that is deliberately NOT implemented).
/// Only <c>FWind.Direction</c> feeds this path; Speed, Accel, Force and LifeTime do not.
/// </summary>
public static class L2StaticMeshSwayStep
{
    /// <summary>FRotator units per degree, 65536/360 = 182.0444 (MaxSwayAngle is in degrees).</summary>
    public const double RotatorUnitsPerDegree = 65536.0 / 360.0;

    /// <summary>S1 advance per FWind::Sway call.</summary>
    public const double S1PerCall = 0.05;

    /// <summary>
    /// [I] The original steps once per drawn frame (vsync, 60 Hz). Fineage steps on a fixed
    /// 60 Hz clock so the motion does not depend on FPS.
    /// </summary>
    public const float CallsPerSecond = 60f;

    /// <summary>Per-actor sway state (S0 side, S1 phase, S2 yaw jitter). Zero = never swayed.</summary>
    public struct State
    {
        public float S0;
        public float S1;
        public float S2;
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
        // [I] target rotator, after Clayton.
        var target = new Vector3Int(
            (int)(vx * mk),
            (int)(orig.y + state.S2 * mk),
            (int)(vy * mk));

        float s = (float)Math.Sin(Math.PI * state.S1 / frequency);
        var result = new Vector3Int(
            orig.x + (int)((target.x - orig.x) * s),
            orig.y + (int)((target.y - orig.y) * s),
            orig.z + (int)((target.z - orig.z) * s));

        state.S1 = (float)(state.S1 + S1PerCall);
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
