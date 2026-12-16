using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Small field-deco bushes (<c>bSwayObject</c> StaticMeshes) sway through
/// <see cref="L2StaticMeshSwaySystem"/> / <see cref="L2StaticMeshSwayStep"/> only — not shader wind.
/// Retail: mesh Frequency / MaxSwayAngle from <c>ue2-staticmesh-sway.tsv</c>; one <c>FWind::Sway</c>
/// per rendered frame (#2348).
/// </summary>
public sealed class FoliageWindSwayEditModeTests
{
    const string ReferenceSmallBushMesh = "field_deco_S.Aden_grass.Aden_gardengrass003";

    static string SwaySystemSource =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "Scripts", "Fineage.Game", "Rendering",
            "L2StaticMeshSwaySystem.cs"));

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
        // tools/interlude-extract/ExportStaticMeshSway.java + ~/Projects/l2-ref/interlude/StaticMeshes/field_deco_S.json
        Assert.AreEqual(1f, frequency, 1e-5f);
        Assert.AreEqual(1f, maxAngle, 1e-5f);
    }

    [Test]
    public void Init_passes_retail_mesh_sway_params_to_the_actor_component()
    {
        Assert.IsTrue(TryParseRetailMeshRow(ReferenceSmallBushMesh, out _, out float frequency, out float maxAngle,
            out _));
        var go = new GameObject("bush");
        try
        {
            var sway = go.AddComponent<L2StaticMeshSway>();
            sway.Init(ReferenceSmallBushMesh, frequency, maxAngle, Vector3Int.zero, Vector3.zero);
            Assert.AreEqual(frequency, sway.Frequency, 1e-5f);
            Assert.AreEqual(maxAngle, sway.MaxSwayAngle, 1e-5f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    /// <summary>
    /// Fails on the fixed 60 Hz sway clock (prod before #2348): that path stepped ~60 times per
    /// second regardless of frame rate, so at 30 fps S1 advanced twice as fast as retail.
    /// </summary>
    [Test]
    public void Sway_system_steps_once_per_rendered_frame_not_fixed_sixty_hertz()
    {
        string src = File.ReadAllText(SwaySystemSource);
        StringAssert.Contains("StepsPerRenderedFrame", src,
            "L2StaticMeshSwaySystem must use StepsPerRenderedFrame (one FWind::Sway per frame, #2348)");
        StringAssert.DoesNotContain("CallsPerSecond", src,
            "fixed CallsPerSecond decouples sway from frame rate and speeds up small bushes (#2348)");
    }

    [Test]
    public void Half_sway_period_call_count_is_frequency_over_S1_per_call()
    {
        Assert.IsTrue(TryParseRetailMeshRow(ReferenceSmallBushMesh, out _, out float frequency, out float maxAngle,
            out _));
        float expectedCalls = frequency / (float)L2StaticMeshSwayStep.S1PerCall;
        Assert.AreEqual(20, expectedCalls, 1e-4f);

        var state = default(L2StaticMeshSwayStep.State);
        float side0 = 0f;
        var wind = new Vector3Int(0, 16384, 0);
        for (int call = 0; call < (int)expectedCalls; call++)
        {
            if (call == 0)
            {
                L2StaticMeshSwayStep.Step(Vector3Int.zero, wind, ref state, frequency, maxAngle, () => 0.5f);
                side0 = state.S0;
                continue;
            }
            L2StaticMeshSwayStep.Step(Vector3Int.zero, wind, ref state, frequency, maxAngle, () => 0.5f);
        }
        Assert.AreNotEqual(side0, state.S0, "FWind::Sway flips S0 after S1 exceeds Frequency");
    }
}