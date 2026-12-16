using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Small field-deco bushes (<c>bSwayObject</c> StaticMeshes) sway through
/// <see cref="L2StaticMeshSwaySystem"/> only — not shader wind.
/// </summary>
public sealed class FoliageWindSwayEditModeTests
{
    const string ReferenceSmallBushMesh = "field_deco_S.Aden_grass.Aden_gardengrass003";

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

    /// <summary>
    /// Drives production <see cref="L2StaticMeshSwaySystem"/> for the reference bush; period and
    /// peak lean must match <see cref="StaticMeshSwayFWindDeltaSecondsInterpretation"/> across frame rates (#2348).
    /// </summary>
    [Test]
    public void Reference_bush_sway_period_and_lean_match_delta_seconds_interpretation_at_multiple_frame_rates()
    {
        Assert.IsTrue(TryParseRetailMeshRow(ReferenceSmallBushMesh, out _, out float frequency, out float maxAngle,
            out _));

        float period30 = SimulateFullCycleSeconds(1f / 30f, 6f, frequency, maxAngle, out float lean30);
        float period60 = SimulateFullCycleSeconds(1f / 60f, 6f, frequency, maxAngle, out float lean60);
        float period144 = SimulateFullCycleSeconds(1f / 144f, 6f, frequency, maxAngle, out float lean144);

        float expectedPeriod = StaticMeshSwayFWindDeltaSecondsInterpretation.FullCycleSecondsAtFrequency1;
        float expectedLean = StaticMeshSwayFWindDeltaSecondsInterpretation.MaxLeanDegreesAtMaxSwayAngle1;
        float tolP = StaticMeshSwayFWindDeltaSecondsInterpretation.PeriodToleranceSeconds;
        float tolL = StaticMeshSwayFWindDeltaSecondsInterpretation.LeanToleranceDegrees;

        Assert.AreEqual(expectedPeriod, period30, tolP, "30 fps full cycle");
        Assert.AreEqual(expectedPeriod, period60, tolP, "60 fps full cycle");
        Assert.AreEqual(expectedPeriod, period144, tolP, "144 fps full cycle");

        Assert.AreEqual(expectedLean, lean30, tolL, "30 fps peak lean");
        Assert.AreEqual(expectedLean, lean60, tolL, "60 fps peak lean");
        Assert.AreEqual(expectedLean, lean144, tolL, "144 fps peak lean");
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