using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Small field-deco bushes (<c>bSwayObject</c> StaticMeshes) sway through
/// <see cref="L2StaticMeshSwaySystem"/> only — not shader wind.
/// </summary>
public sealed class FoliageWindSwayEditModeTests
{
    const string ReferenceSmallBushMesh = "field_deco_S.Aden_grass.Aden_gardengrass003";

    static readonly Vector3Int Wind = new Vector3Int(0, 16384, 0);

    [SetUp]
    public void SetUp() => L2StaticMeshSwaySystem.ResetWindCacheForTests();

    static string MeshTablePath =>
        Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.MeshTableRelative);

    static bool TryParseRetailMeshRow(string mesh, out bool sways, out float frequency, out float maxSwayAngle,
        out string package)
    {
        sways = false;
        frequency = 0f;
        maxSwayAngle = 0f;
        package = null;
        if (!File.Exists(MeshTablePath))
        {
            Assert.Fail("missing retail mesh table at " + MeshTablePath);
            return false;
        }
        foreach (string line in File.ReadLines(MeshTablePath))
        {
            if (line.StartsWith("mesh\t", StringComparison.Ordinal))
                continue;
            string[] c = line.Split('\t');
            if (c.Length != 5 || !string.Equals(c[0], mesh, StringComparison.OrdinalIgnoreCase))
                continue;
            if (c[2] != "0" && c[2] != "1")
                Assert.Fail("invalid bSwayObject for " + mesh + " at " + MeshTablePath);
            if (!float.TryParse(c[3], NumberStyles.Float, CultureInfo.InvariantCulture, out frequency)
                || !float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out maxSwayAngle))
                Assert.Fail("unparseable Frequency/MaxSwayAngle for " + mesh);
            sways = c[2] == "1";
            package = c[1];
            return true;
        }
        return false;
    }

    [Test]
    public void Reference_small_bush_retail_frequency_and_max_sway_angle()
    {
        Assert.IsTrue(TryParseRetailMeshRow(ReferenceSmallBushMesh, out bool sways, out float frequency,
            out float maxAngle, out string pkg), ReferenceSmallBushMesh + " missing from " + MeshTablePath);
        Assert.IsTrue(sways, ReferenceSmallBushMesh + " must have bSwayObject in the retail bake");
        Assert.AreEqual("field_deco_S", pkg);
        Assert.AreEqual(1f, frequency, 1e-5f);
        Assert.AreEqual(1f, maxAngle, 1e-5f);
    }

    [Test]
    public void Half_wave_at_frequency_2_matches_dev_sixty_fps_phase_rate()
    {
        const float frequency = 2f;
        float halfWave = MeasureHalfWaveSeconds(frequency, 1f, () => 0.25f);
        Assert.AreEqual(StaticMeshSwayFWindDeltaSecondsInterpretation.HalfWaveSecondsAtFrequency2, halfWave,
            StaticMeshSwayFWindDeltaSecondsInterpretation.PeriodToleranceSeconds);
    }

    [Test]
    public void Step_phase_and_pose_match_for_equal_wall_time_at_30_60_and_120_steps_per_second()
    {
        const float wallSeconds = 1f;
        const float frequency = 1f;
        const float maxAngle = 1f;
        float tol = StaticMeshSwayFWindDeltaSecondsInterpretation.PhaseTolerance;

        SimulateDirectSteps(60, wallSeconds, frequency, maxAngle, out float s1_60, out _, out Vector3Int pose60);
        foreach (int stepsPerSecond in new[] { 30, 120, 240 })
        {
            SimulateDirectSteps(stepsPerSecond, wallSeconds, frequency, maxAngle, out float s1, out _, out Vector3Int pose);
            Assert.AreEqual(s1_60, s1, tol, "S1 after 1s at " + stepsPerSecond + " vs 60 steps/s");
            Assert.AreEqual(pose60, pose, "pose at folded phase after 1s at " + stepsPerSecond + " vs 60 steps/s");
        }
    }

    [Test]
    public void Large_hitch_advances_phase_in_O1_without_hanging()
    {
        const float frequency = 2f;
        const float maxAngle = 1f;
        var state = default(L2StaticMeshSwayStep.State);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, frequency, maxAngle, 600f, () => 0.25f);
        sw.Stop();

        Assert.Less(sw.ElapsedMilliseconds, 50, "600 s hitch must not iterate per reference tick");
        Assert.GreaterOrEqual(state.S1, 0f);
        Assert.Less(state.S1, frequency);
    }

    [Test]
    public void Reference_bush_sway_period_and_lean_match_dev_sixty_hz_in_seconds_at_multiple_frame_rates()
    {
        Assert.IsTrue(TryParseRetailMeshRow(ReferenceSmallBushMesh, out _, out float frequency, out float maxAngle,
            out _));

        float period30 = SimulateFullCycleSeconds(1f / 30f, 3f, frequency, maxAngle, out float lean30);
        float period60 = SimulateFullCycleSeconds(1f / 60f, 3f, frequency, maxAngle, out float lean60);
        float period120 = SimulateFullCycleSeconds(1f / 120f, 3f, frequency, maxAngle, out float lean120);

        float expectedPeriod = StaticMeshSwayFWindDeltaSecondsInterpretation.FullCycleSecondsAtFrequency1;
        float expectedLean = StaticMeshSwayFWindDeltaSecondsInterpretation.MaxLeanDegreesAtMaxSwayAngle1;
        float tolP = StaticMeshSwayFWindDeltaSecondsInterpretation.PeriodToleranceSeconds;
        float tolL = StaticMeshSwayFWindDeltaSecondsInterpretation.LeanToleranceDegrees;

        Assert.AreEqual(expectedPeriod, period30, tolP, "30 fps full cycle");
        Assert.AreEqual(expectedPeriod, period60, tolP, "60 fps full cycle");
        Assert.AreEqual(expectedPeriod, period120, tolP, "120 fps full cycle");

        Assert.AreEqual(expectedLean, lean30, tolL, "30 fps peak lean");
        Assert.AreEqual(expectedLean, lean60, tolL, "60 fps peak lean");
        Assert.AreEqual(expectedLean, lean120, tolL, "120 fps peak lean");
    }

    static void SimulateDirectSteps(int stepsPerSecond, float wallSeconds, float frequency, float maxAngle,
        out float s1, out float s0, out Vector3Int poseAtPhase)
    {
        float dt = wallSeconds / stepsPerSecond;
        var state = default(L2StaticMeshSwayStep.State);
        for (int i = 0; i < stepsPerSecond; i++)
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, frequency, maxAngle, dt, () => 0.25f);
        s1 = state.S1;
        s0 = state.S0;
        poseAtPhase = L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, frequency, maxAngle, 0f, () => 0.25f);
    }

    static float MeasureHalfWaveSeconds(float frequency, float maxAngle, Func<float> rand)
    {
        var state = default(L2StaticMeshSwayStep.State);
        float side0 = 0f;
        float t = 0f;
        const float dt = 1f / 120f;
        var orig = Vector3Int.zero;
        while (t < 5f)
        {
            L2StaticMeshSwayStep.Step(orig, Wind, ref state, frequency, maxAngle, dt, rand);
            t += dt;
            if (state.S0 == 0f)
                continue;
            if (side0 == 0f)
            {
                side0 = state.S0;
                continue;
            }
            if (Math.Sign(state.S0) != Math.Sign(side0))
                return t;
        }
        Assert.Fail("half-wave not observed for F=" + frequency);
        return -1f;
    }

    static float SimulateFullCycleSeconds(float frameDelta, float maxSeconds, float frequency, float maxAngle,
        out float peakLeanDegrees)
    {
        var go = new GameObject("foliage-sway-sim");
        try
        {
            var sway = go.AddComponent<L2StaticMeshSway>();
            sway.Init(ReferenceSmallBushMesh, frequency, maxAngle, Vector3Int.zero, Vector3.zero);

            float t = 0f;
            float initialSign = 0f;
            bool sawOppositeSign = false;
            float fullCycleSeconds = -1f;
            peakLeanDegrees = 0f;
            Vector3 up0 = Vector3.up;

            while (t < maxSeconds && fullCycleSeconds < 0f)
            {
                L2StaticMeshSwaySystem.Tick(frameDelta);
                t += frameDelta;

                float lean = Vector3.Angle(up0, sway.transform.up);
                if (lean > peakLeanDegrees)
                    peakLeanDegrees = lean;

                float s0 = sway.State.S0;
                if (s0 == 0f)
                    continue;
                if (initialSign == 0f)
                {
                    initialSign = s0;
                    continue;
                }
                if (!sawOppositeSign)
                {
                    if (Math.Sign(s0) != Math.Sign(initialSign))
                        sawOppositeSign = true;
                    continue;
                }
                if (Math.Sign(s0) == Math.Sign(initialSign))
                    fullCycleSeconds = t;
            }

            Assert.Greater(fullCycleSeconds, 0f,
                "full S0 cycle not observed in " + maxSeconds + "s at dt=" + frameDelta);
            return fullCycleSeconds;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}