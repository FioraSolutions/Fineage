using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class L2StaticMeshSwayEditModeTests
{
    static readonly Vector3Int Wind = new Vector3Int(0, 16384, 0);

    [Test]
    public void ParseActors_rejects_missing_mesh_rows()
    {
        var into = new Dictionary<string, List<L2StaticMeshSwayData.Actor>>(StringComparer.OrdinalIgnoreCase);
        string[] lines =
        {
            "tile\tactor\tmesh\tpackage\tstatus\tx\ty\tz\tpitch\tyaw\troll\tFrequency\tMaxSwayAngle",
            "17_25\tStaticMeshActor1\tGiran_Village_S.Giran_Platform01\tGiran_Village_S\tmissing-mesh\t0\t0\t0\t0\t0\t0\t\t",
        };
        var ex = Assert.Throws<InvalidDataException>(() => L2StaticMeshSwayData.ParseActors(lines, "test.tsv", into));
        StringAssert.Contains("missing-mesh", ex.Message);
        StringAssert.Contains("Giran_Platform01", ex.Message);
    }

    [Test]
    public void Committed_actor_index_has_no_missing_mesh_rows()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.ActorsRelative);
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tile\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 5)
                continue;
            Assert.AreNotEqual(L2StaticMeshSwayData.StatusMissingMesh, cells[4], path + ": " + line);
        }
    }

    [Test]
    public void Wind_rotation_matches_committed_streaming_assets_before_tick()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        Assert.IsTrue(L2StaticMeshSwayData.TryParseWindDirection(File.ReadAllText(path), path, out Vector3 dir), path);
        Assert.AreEqual(Wind, L2StaticMeshSwayStep.DirectionRotation(dir));
    }

    [Test]
    public void DestroyImmediate_unregisters_from_active_list()
    {
        int baseline = L2StaticMeshSway.ActiveCount;
        var go = new GameObject("sway-unregister");
        try
        {
            var sway = go.AddComponent<L2StaticMeshSway>();
            sway.Init("test.mesh", 1f, 1f, Vector3Int.zero, Vector3.zero);
            Assert.AreEqual(baseline + 1, L2StaticMeshSway.ActiveCount);
        }
        finally
        {
            go.SetActive(false);
            Object.DestroyImmediate(go);
        }
        Assert.AreEqual(baseline, L2StaticMeshSway.ActiveCount);
    }

    [Test]
    public void Hitch_keeps_S1_in_half_open_range_zero_inclusive_F_exclusive()
    {
        const float frequency = 2f;
        var state = default(L2StaticMeshSwayStep.State);
        L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, frequency, 1f, 600f, () => 0.25f);
        Assert.GreaterOrEqual(state.S1, 0f);
        Assert.Less(state.S1, frequency);
    }

    [Test]
    public void Step_rejects_invalid_frequency_max_angle_and_delta()
    {
        var state = default(L2StaticMeshSwayStep.State);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, float.NaN, 1f, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, float.PositiveInfinity, 1f, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, -1f, 1f, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, float.NaN, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, float.PositiveInfinity, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, -0.01f, 1f, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, 1f, float.NaN, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, 1f, float.NegativeInfinity, () => 0.5f));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 1f, 1f, -0.01f, () => 0.5f));
    }

    [Test]
    public void Tick_rejects_invalid_delta_time()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => L2StaticMeshSwaySystem.Tick(float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => L2StaticMeshSwaySystem.Tick(float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => L2StaticMeshSwaySystem.Tick(-0.01f));
        Assert.DoesNotThrow(() => L2StaticMeshSwaySystem.Tick(0f));
    }

    [Test]
    public void Large_hitch_step_completes_without_spinning()
    {
        var state = default(L2StaticMeshSwayStep.State);
        var sw = Stopwatch.StartNew();
        L2StaticMeshSwayStep.Step(Vector3Int.zero, Wind, ref state, 2f, 1f, 600f, () => 0.25f);
        sw.Stop();
        Assert.Less(sw.ElapsedMilliseconds, 50);
    }
}