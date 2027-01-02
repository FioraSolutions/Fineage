using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The user placement rule (hero and remote): root = server XZ at the walkable height within tolerance of the server
/// height + the race's data offset; no ground is a reported state, never a default; the feet are read from the
/// skeleton, never from skinned-mesh bounds (a body with no body mesh yet reports head-height bounds).
/// </summary>
public sealed class PawnPlacementEditModeTests
{
    [TearDown]
    public void TearDown() => PawnFeetProfile.ResetForTests();

    [Test]
    public void Root_stands_on_the_walk_mesh_within_tolerance_and_keeps_server_xz()
    {
        var floors = new List<float> { 10.0f, 14.0f };
        PawnPlacement.Result r = PawnPlacement.Resolve(new Vector3(3f, 10.8f, -7f), floors, 0f);

        Assert.IsTrue(r.Grounded);
        Assert.AreEqual(10.0f, r.Root.y, 1e-4f);
        Assert.AreEqual(3f, r.Root.x, 1e-6f);
        Assert.AreEqual(-7f, r.Root.z, 1e-6f);
    }

    [Test]
    public void Race_offset_is_data_added_to_the_ground_once()
    {
        var floors = new List<float> { 10.0f };
        PawnPlacement.Result r = PawnPlacement.Resolve(new Vector3(0f, 10.2f, 0f), floors, 0.06f);

        Assert.AreEqual(10.06f, r.Root.y, 1e-4f);
        Assert.AreEqual(10.0f, r.GroundY, 1e-4f);
    }

    [Test]
    public void No_walkable_ground_is_not_grounded_and_keeps_the_server_height()
    {
        PawnPlacement.Result none = PawnPlacement.Resolve(new Vector3(0f, 25f, 0f), new List<float>(), 0f);
        Assert.IsFalse(none.Grounded);
        Assert.AreEqual(25f, none.Root.y, 1e-6f);

        // A basement shell 9 m down is not ground for a pawn at the server height.
        PawnPlacement.Result far = PawnPlacement.Resolve(new Vector3(0f, 25f, 0f), new List<float> { 16f }, 0f);
        Assert.IsFalse(far.Grounded);
    }

    [Test]
    public void Missing_ground_error_names_the_tile_the_coordinates_and_the_object()
    {
        Vector3 unity = VectorUtils.ConvertPosToUnity(new Vector3(-84000f, 243000f, -3500f));
        string msg = PawnPlacement.DescribeMissingGround(4242, "Nikita", unity);

        StringAssert.Contains("id=4242", msg);
        StringAssert.Contains("name='Nikita'", msg);
        StringAssert.Contains("tile=" + VectorUtils.GetSwMapName(new Vector3(-84000f, 243000f, -3500f)), msg);
        StringAssert.Contains("l2=(-84000,243000,-3500)", msg);
    }

    [Test]
    public void Lowest_foot_clearance_during_clip_uses_the_minimum_sample()
    {
        var root = new GameObject("pawn");
        var foot = new GameObject("Bip01_L_Toe0");
        foot.transform.SetParent(root.transform, false);
        var clip = new AnimationClip { name = "test", legacy = true };
        clip.SetCurve(
            "Bip01_L_Toe0",
            typeof(Transform),
            "localPosition.y",
            new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(1f, -0.35f)));
        try
        {
            Assert.IsTrue(
                PawnPlacement.TryMeasureLowestFootClearanceDuringClip(root, clip, 4, out float lowest));
            Assert.Less(lowest, PawnFeetProfile.MinFootBoneClearanceMeters);
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(clip);
        }
    }

    [Test]
    public void Foot_clearance_reads_the_skeleton_and_ignores_head_height_meshes()
    {
        var root = new GameObject("pawn");
        root.transform.position = new Vector3(0f, 5f, 0f);
        try
        {
            Child(root, "Bip01_L_Foot", 0.09f);
            Child(root, "Bip01_L_Toe0", 0.03f);
            Child(root, "Bip01_L_Toe0Nub", -0.40f);
            // Face/hair at spawn time: a skinned renderer bounds would say "feet at 1.5 m".
            Child(root, "face", 1.5f).AddComponent<SkinnedMeshRenderer>();

            Assert.IsTrue(PawnPlacement.TryMeasureFootClearance(root.transform, out float clearance));
            Assert.AreEqual(0.03f, clearance, 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Feet_verification_runs_once_per_race_and_rejects_a_pivot_that_is_not_the_sole()
    {
        var root = new GameObject("pawn");
        try
        {
            Child(root, "Bip01_L_Toe0", 0.9f);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("race=MDarkElf"));
            Assert.IsFalse(PawnFeetProfile.VerifyOnce(CharacterRaceAnimation.MDarkElf, root.transform, out float c));
            Assert.AreEqual(0.9f, c, 1e-4f);

            // Cached: no second measurement, no second error, even though the rig changed.
            root.transform.GetChild(0).localPosition = Vector3.zero;
            Assert.IsFalse(PawnFeetProfile.VerifyOnce(CharacterRaceAnimation.MDarkElf, root.transform, out _));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Grounding_tolerance_rule_is_shared_by_every_caller()
    {
        var ys = new List<float> { 3.0f };
        Assert.IsTrue(WorldGrounding.TryPick(3.9f, ys, out float y));
        Assert.AreEqual(3.0f, y, 1e-6f);
        Assert.IsFalse(WorldGrounding.TryPick(3.0f + WorldGrounding.SnapToleranceMeters + 0.01f, ys, out _));
    }

    static GameObject Child(GameObject root, string name, float yAboveRoot)
    {
        var c = new GameObject(name);
        c.transform.SetParent(root.transform, false);
        c.transform.position = root.transform.position + new Vector3(0f, yAboveRoot, 0f);
        return c;
    }
}
