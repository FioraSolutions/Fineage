using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The original StaticMesh sway: FWind::Sway turns the whole actor of a bSwayObject mesh
/// (<see cref="L2StaticMeshSwayStep"/>, driven by <see cref="L2StaticMeshSwaySystem"/>).
/// The #2000/#2007 shader crown displacement is gone; the leaf D3D9 render state guard stays.
///
/// Shader sources are read from <c>Assets</c> (text assets, not compiled objects), so the
/// paths go through <see cref="Application.dataPath"/> rather than the repository root:
/// the CI workspace layout is not <c>&lt;project&gt;/../..</c>.
/// </summary>
public sealed class TreeWindSwayEditModeTests
{
    const string WorldShaders = "Resources/Data/Shaders/World";
    const string LeafShader = "L2TreeLeafModulate2X.shader";
    const string BarkShader = "L2TreeModulate2X.shader";
    const string Common = "L2TreeCommon.hlsl";

    // Env.int [WIND] Direction=(X=0,Y=1) -> FVector::Rotation() yaw 16384.
    static readonly Vector3Int Wind = new Vector3Int(0, 16384, 0);
    static readonly double K = L2StaticMeshSwayStep.RotatorUnitsPerDegree;

    /// <summary>One reference sway frame at 60 Hz (see <see cref="L2StaticMeshSwayStep.ReferenceFrameRate"/>).</summary>
    static float SimulationStepSeconds => 1f / L2StaticMeshSwayStep.ReferenceFrameRate;

    static string ShaderPath(string file) => Path.Combine(Application.dataPath, WorldShaders, file);

    [Test]
    public void Shader_has_no_crown_displacement()
    {
        foreach (string file in new[] { Common, LeafShader, BarkShader })
        {
            string source = File.ReadAllText(ShaderPath(file));
            StringAssert.DoesNotContain("L2_TreeSwayWorld", source, file + " must not displace vertices; the actor turns");
            StringAssert.DoesNotContain("_SwayAmplitude", source, file);
            StringAssert.DoesNotContain("_L2WindDirection", source, file);
            StringAssert.DoesNotContain("_L2WindVector", source, file);
            if (source.Contains("_SwaySpeed", StringComparison.Ordinal))
            {
                StringAssert.Contains("[HideInInspector] _SwaySpeed", source,
                    file + " may declare retail _SwaySpeed on the material only, not in HLSL");
                StringAssert.DoesNotContain("L2_TreeSwayWorld", source, file);
            }
        }
    }

    [Test]
    public void Rotator_unit_is_65536_over_360()
    {
        Assert.AreEqual(182.0444444, K, 1e-6);
    }

    [Test]
    public void Wind_direction_comes_from_env_int()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        Assert.IsTrue(L2StaticMeshSwayData.TryParseWindDirection(File.ReadAllText(path), path, out Vector3 dir));
        Assert.AreEqual(new Vector3(0f, 1f, 0f), dir);
        Assert.AreEqual(Wind, L2StaticMeshSwayStep.DirectionRotation(dir));
    }

    [Test]
    public void Shortest_arc_is_the_signed_distance_on_one_turn()
    {
        const int turn = L2StaticMeshSwayStep.RotatorUnitsPerTurn;
        Assert.AreEqual(0, L2StaticMeshSwayStep.ShortestArc(0, 0));
        Assert.AreEqual(0, L2StaticMeshSwayStep.ShortestArc(0, turn));
        Assert.AreEqual(0, L2StaticMeshSwayStep.ShortestArc(turn, 0));
        Assert.AreEqual(0, L2StaticMeshSwayStep.ShortestArc(-turn, turn));
        Assert.AreEqual(100, L2StaticMeshSwayStep.ShortestArc(0, 100));
        Assert.AreEqual(-100, L2StaticMeshSwayStep.ShortestArc(100, 0));
        // A difference of one turn minus an angle is the small negative angle, not a near-full one.
        Assert.AreEqual(-100, L2StaticMeshSwayStep.ShortestArc(0, turn - 100));
        Assert.AreEqual(100, L2StaticMeshSwayStep.ShortestArc(0, -(turn - 100)));
        // Every result stays inside half a turn, for any pair of rotators.
        var rng = new System.Random(11);
        for (int i = 0; i < 2000; i++)
        {
            int from = rng.Next(-3 * turn, 3 * turn);
            int to = rng.Next(-3 * turn, 3 * turn);
            int arc = L2StaticMeshSwayStep.ShortestArc(from, to);
            Assert.GreaterOrEqual(arc, -L2StaticMeshSwayStep.HalfTurn, from + "->" + to);
            Assert.LessOrEqual(arc, L2StaticMeshSwayStep.HalfTurn, from + "->" + to);
            // and applying it lands on the same pose as `to`, modulo one turn
            Assert.AreEqual(((to % turn) + turn) % turn, (((from + arc) % turn) + turn) % turn, from + "->" + to);
        }
    }

    /// <summary>
    /// The written form of a rotator must not change the motion. UE rotators repeat every 65536,
    /// so <c>Orig</c>, <c>Orig + 65536</c> and <c>Orig − 65536</c> are the same starting pose and
    /// every step has to draw the same one. Before #2066 the target was reached by plain
    /// subtraction, so a dump written one turn away swung the prop almost the whole circle.
    /// </summary>
    [Test]
    public void Rotators_one_turn_apart_draw_the_same_pose_at_every_step()
    {
        const int turn = L2StaticMeshSwayStep.RotatorUnitsPerTurn;
        var rng = new System.Random(3);
        Func<float> rand = () => (float)rng.NextDouble();
        foreach (float m in new[] { 0.5f, 1f, 2.5f })
        {
            foreach (int yaw in new[] { 0, 16384, -26016, 40000 })
            {
                var origins = new[]
                {
                    new Vector3Int(-100, yaw, -2048),
                    new Vector3Int(-100 + turn, yaw + turn, -2048 + turn),
                    new Vector3Int(-100 - turn, yaw - turn, -2048 - turn),
                };
                var states = new[]
                {
                    default(L2StaticMeshSwayStep.State),
                    default(L2StaticMeshSwayStep.State),
                    default(L2StaticMeshSwayStep.State),
                };
                // Same random side and jitter for all three, or the comparison is meaningless.
                foreach (float seed in new[] { 0.25f, 0.75f })
                {
                    for (int call = 0; call < 40 * 15; call++)
                    {
                        var drawn = new Vector3Int[3];
                        for (int i = 0; i < 3; i++)
                        {
                            var local = states[i];
                            drawn[i] = L2StaticMeshSwayStep.Step(origins[i], Wind, ref local, 15f, m,
                                SimulationStepSeconds, () => seed);
                            states[i] = local;
                        }
                        for (int i = 1; i < 3; i++)
                        {
                            Assert.AreEqual(PoseOf(drawn[0]), PoseOf(drawn[i]), "M=" + m + " yaw=" + yaw
                                + " call=" + call + ": orig and orig" + (i == 1 ? "+" : "-") + "65536 must draw one pose");
                        }
                    }
                }
            }
        }
    }

    /// <summary>Rotator reduced to the pose it draws: each axis mod one turn.</summary>
    static Vector3Int PoseOf(Vector3Int rotator)
    {
        const int turn = L2StaticMeshSwayStep.RotatorUnitsPerTurn;
        return new Vector3Int(((rotator.x % turn) + turn) % turn, ((rotator.y % turn) + turn) % turn,
            ((rotator.z % turn) + turn) % turn);
    }

    [Test]
    public void Side_flips_after_each_half_wave_and_full_cycle_covers_two_F_seconds()
    {
        foreach (float f in new[] { 1f, 5f, 10f, 15f, 18f })
        {
            var state = default(L2StaticMeshSwayStep.State);
            int halfWaveSteps = Mathf.RoundToInt(f / L2StaticMeshSwayStep.StepPerReferenceFrame);
            float elapsed = 0f;
            var orig = new Vector3Int(0, 0, 0);
            for (int step = 1; step <= 2 * halfWaveSteps; step++)
            {
                Vector3Int rot = L2StaticMeshSwayStep.Step(orig, Wind, ref state, f, 1f, SimulationStepSeconds,
                    () => 0.25f);
                elapsed += SimulationStepSeconds;
                // Wind yaw 90 deg on an unturned actor: V = (0, S0, 0), so the lean is all roll.
                if (step == halfWaveSteps / 2)
                    Assert.Greater(rot.z, 0, "F=" + f + ": first half-wave leans to S0=+1");
                if (step == halfWaveSteps + halfWaveSteps / 2)
                    Assert.Less(rot.z, 0, "F=" + f + ": second half-wave leans the other way");
                if (step == halfWaveSteps)
                    Assert.AreEqual(-1f, state.S0, "F=" + f + ": side flips after F seconds of phase");
                if (step == 2 * halfWaveSteps)
                    Assert.AreEqual(2f * f / L2StaticMeshSwayStep.UnitsPerSecond, elapsed, 0.01f,
                        "F=" + f + ": two half-waves in seconds");
            }
            Assert.AreEqual(1f, state.S0, "F=" + f + ": a full cycle restores S0");
            Assert.AreEqual(0f, state.S1, 1e-4f, "F=" + f + ": phase folds to start after a full cycle");
        }
    }

    [Test]
    public void Lean_never_exceeds_MaxSwayAngle()
    {
        var rng = new System.Random(7);
        Func<float> rand = () => (float)rng.NextDouble();
        foreach (float m in new[] { 1f, 2.5f })
        {
            for (int yaw = 0; yaw < 65536; yaw += 4096)
            {
                var orig = new Vector3Int(0, yaw, 0);
                var state = default(L2StaticMeshSwayStep.State);
                Vector3 up0 = L2StaticMeshSwayStep.ToUnity(orig) * Vector3.up;
                for (int call = 0; call < 40 * 15 * 2; call++)
                {
                    Vector3Int rot = L2StaticMeshSwayStep.Step(orig, Wind, ref state, 15f, m, SimulationStepSeconds,
                        rand);
                    double tilt = Math.Sqrt((double)rot.x * rot.x + (double)rot.z * rot.z);
                    Assert.LessOrEqual(tilt, m * K + 1e-6, "pitch+roll is one lean of at most M");
                    // [I] S2 = 0.5·M·(rand − 0.5) and R.Yaw = Orig.Yaw + S2·M·K, so the jitter is ≤ M²/4.
                    Assert.LessOrEqual(Math.Abs(rot.y - yaw), 0.25 * m * m * K + 1, "S2 yaw jitter is within M²/4");
                    float lean = Vector3.Angle(up0, L2StaticMeshSwayStep.ToUnity(rot) * Vector3.up);
                    Assert.LessOrEqual(lean, m + 0.01f, "lean in degrees");
                }
            }
        }
    }

    [Test]
    public void Whole_actor_turns_around_its_location()
    {
        var root = new GameObject("StaticMeshes");
        try
        {
            var tree = new GameObject("tree");
            tree.transform.SetParent(root.transform, false);
            tree.transform.localPosition = new Vector3(10f, 2f, 3f);
            var sway = tree.AddComponent<L2StaticMeshSway>();
            sway.Init("speaking_tree_s.tree.splandtree1", 15f, 1f, Vector3Int.zero, tree.transform.localPosition);
            Quaternion before = tree.transform.localRotation;
            for (int i = 0; i < 150; i++)
                sway.Advance(SimulationStepSeconds, Wind, () => 0.25f);
            Assert.AreEqual(new Vector3(10f, 2f, 3f), tree.transform.localPosition, "pivot stays at the Location");
            float angle = Quaternion.Angle(before, tree.transform.localRotation);
            Assert.Greater(angle, 0.5f);
            Assert.LessOrEqual(angle, 1.01f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Tile_bind_sways_only_bSwayObject_meshes()
    {
        IReadOnlyList<L2StaticMeshSwayData.Actor> actors = L2StaticMeshSwayData.ForTile("17_25");
        L2StaticMeshSwayData.Actor swaying = null;
        for (int i = 0; i < actors.Count && swaying == null; i++)
        {
            if (actors[i].Status == L2StaticMeshSwayData.StatusSway && actors[i].Mesh == "speaking_tree_s.tree.splandtree1")
                swaying = actors[i];
        }
        Assert.IsNotNull(swaying, "17_25 must index the Talking Island splandtree1 actors");
        Assert.AreEqual(15f, swaying.Frequency);
        Assert.AreEqual(1f, swaying.MaxSwayAngle);

        var root = new GameObject("StaticMeshes");
        try
        {
            var tree = new GameObject(swaying.Mesh);
            tree.transform.SetParent(root.transform, false);
            tree.transform.localPosition = VectorUtils.ConvertPosToUnity(swaying.LocationUu);
            // Same package, no bSwayObject (speaking_tree_s.Tree_A.splandtree1_A), same spot.
            var planted = new GameObject("speaking_tree_s.Tree_A.splandtree1_A");
            planted.transform.SetParent(root.transform, false);
            planted.transform.localPosition = tree.transform.localPosition;

            // The rest of 17_25 is not in this synthetic root; those actors log as unplaced.
            LogAssert.ignoreFailingMessages = true;
            int bound = L2StaticMeshSwaySystem.BindTile("17_25", root);
            LogAssert.ignoreFailingMessages = false;

            Assert.AreEqual(1, bound);
            Assert.IsNotNull(tree.GetComponent<L2StaticMeshSway>());
            Assert.IsNull(planted.GetComponent<L2StaticMeshSway>(), "a mesh without bSwayObject never sways");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Leaf_keeps_the_original_d3d9_render_state()
    {
        string source = File.ReadAllText(ShaderPath(LeafShader));
        // Blend, ZWrite, cull and AlphaRef are per-material D3D9 state from the original
        // props. A hard-coded blend pair or `ZWrite Off` turned the crown into blended
        // cardboard because inner quads stopped occluding each other (#2010).
        StringAssert.Contains("Blend [_SrcBlend] [_DstBlend]", source,
            "leaf blend must come from the material's OutputBlending, not a constant pair");
        StringAssert.DoesNotContain("Blend SrcAlpha OneMinusSrcAlpha", source,
            "no hardcoded blend in the leaf shader");
        StringAssert.Contains("clip(a - _Cutoff - 1e-5)", File.ReadAllText(ShaderPath(Common)),
            "D3D9 AlphaFunc GREATER is strict: alpha == AlphaRef is discarded");
        StringAssert.Contains("ZWrite [_ZWrite]", source,
            "leaf depth write must come from the material's ZWrite, not a constant");
        StringAssert.Contains("_L2TreatAsTwoSided", source,
            "TreatAsTwoSided must flip the backface normal, or both sides of a leaf bake flat");
        StringAssert.Contains("FRONT_FACE_SEMANTIC", source,
            "the side of the quad is only known in the fragment shader");
    }

    [Test]
    public void Leaf_and_chain_shaders_have_depth_and_depth_normals_passes()
    {
        // Under URP depth priming a queue <= 2500 shader without these passes writes no
        // depth, so its colour pass fails ZTest Equal and the mesh disappears.
        foreach (string name in new[] { L2Ue2MaterialApply.TreeLeafShaderName, "L2/World/Ue2Chain", "L2/World/TreeModulate2X" })
        {
            Shader shader = Shader.Find(name);
            Assert.IsNotNull(shader, name + " missing");
            var material = new Material(shader);
            try
            {
                Assert.GreaterOrEqual(material.FindPass("DepthOnly"), 0, name + " has no DepthOnly pass");
                Assert.GreaterOrEqual(material.FindPass("DepthNormalsOnly"), 0, name + " has no DepthNormalsOnly pass");
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), name + " has shader compile errors");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }

    [Test]
    public void Tree_wind_guard_script_exists()
    {
        string script = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "scripts", "check-tree-wind-sway.py"));
        if (!File.Exists(script))
        {
            // The CI workspace is not <project>/../..; fall back to the repository-relative copy.
            script = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "scripts", "check-tree-wind-sway.py"));
        }

        Assert.IsTrue(File.Exists(script), "missing CI guard scripts/check-tree-wind-sway.py");
    }
}
