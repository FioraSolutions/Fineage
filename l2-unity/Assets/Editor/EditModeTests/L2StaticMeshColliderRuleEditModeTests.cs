using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Exhaustive unit tests for the UE2 StaticMeshActor + StaticMesh.Materials[].EnableCollision
/// collider and layer rule (PR 2b).
/// </summary>
public sealed class L2StaticMeshColliderRuleEditModeTests
{
    readonly List<UnityEngine.Object> _cleanup = new List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                UnityEngine.Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    static L2StaticMeshActorCollisionDefaults MakeFlags(
        bool collideActors,
        bool blockActors,
        bool blockPlayers,
        bool blockZeroExtent,
        bool blockNonZeroExtent,
        L2StaticMeshActorCollisionFlagMask mask = L2StaticMeshActorCollisionFlagMask.AllRequired)
    {
        return new L2StaticMeshActorCollisionDefaults
        {
            bCollideActors = collideActors,
            bBlockActors = blockActors,
            bBlockPlayers = blockPlayers,
            bBlockKarma = true,
            bBlockZeroExtentTraces = blockZeroExtent,
            bBlockNonZeroExtentTraces = blockNonZeroExtent,
            parsedFlagsMask = mask,
        };
    }

    Mesh MakeThreeSubmeshMesh()
    {
        var mesh = new Mesh { name = "RuleTestMesh" };
        var verts = new Vector3[12];
        for (int i = 0; i < 12; i++)
            verts[i] = new Vector3(i, i * 0.5f, 0f);
        mesh.vertices = verts;
        mesh.subMeshCount = 3;
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.SetTriangles(new[] { 4, 5, 6, 4, 6, 7 }, 1);
        mesh.SetTriangles(new[] { 8, 9, 10, 8, 10, 11 }, 2);
        mesh.RecalculateBounds();
        _cleanup.Add(mesh);
        return mesh;
    }

    Material MakeMat(string name)
    {
        Shader shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = name };
        _cleanup.Add(mat);
        return mat;
    }

    static L2Ue2StaticMeshCollisionIndex MakeIndex(params L2Ue2StaticMeshCollisionEntry[] entries) =>
        new L2Ue2StaticMeshCollisionIndex(entries);

    [Test]
    public void Missing_t3d_flag_throws_error()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var incomplete = MakeFlags(
            true, true, true, true, true,
            L2StaticMeshActorCollisionFlagMask.AllRequired & ~L2StaticMeshActorCollisionFlagMask.BlockNonZeroExtentTraces);

        var ex = Assert.Throws<InvalidDataException>(() =>
            L2StaticMeshColliderBake.EvaluateActorRule(incomplete, mesh, null, "Pkg.MeshA", "Actor1", MakeIndex()));
        StringAssert.Contains("bBlockNonZeroExtentTraces", ex.Message);
    }

    [Test]
    public void Mixed_flags_move_true_click_false_throws_error()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var mixed = MakeFlags(collideActors: true, blockActors: true, blockPlayers: true, blockZeroExtent: false, blockNonZeroExtent: true);

        var ex = Assert.Throws<NotSupportedException>(() =>
            L2StaticMeshColliderBake.EvaluateActorRule(mixed, mesh, null, "Pkg.MeshA", "Actor1", MakeIndex()));
        StringAssert.Contains("mixed flags not supported yet", ex.Message);
    }

    [Test]
    public void Mixed_flags_move_false_click_true_throws_error()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var mixed = MakeFlags(collideActors: true, blockActors: false, blockPlayers: false, blockZeroExtent: true, blockNonZeroExtent: false);

        var ex = Assert.Throws<NotSupportedException>(() =>
            L2StaticMeshColliderBake.EvaluateActorRule(mixed, mesh, null, "Pkg.MeshA", "Actor1", MakeIndex()));
        StringAssert.Contains("mixed flags not supported yet", ex.Message);
    }

    [Test]
    public void Move_false_and_click_false_gives_no_collider_and_default_layer_without_needing_index_row()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var noCol = MakeFlags(collideActors: false, blockActors: false, blockPlayers: false, blockZeroExtent: false, blockNonZeroExtent: false);

        // Even with an empty index (no row for meshRef), move==false returns NoCollider + Default.
        var res = L2StaticMeshColliderBake.EvaluateActorRule(noCol, mesh, null, "rhion_orc_dungeon_s.rhion_orc_light_S01", "Actor1", MakeIndex());
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.NoCollider, res.Kind);
        Assert.IsNull(res.Mesh);
        Assert.AreEqual("Default", res.LayerName);
    }

    [Test]
    public void Missing_index_row_when_move_true_throws_error()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);

        var ex = Assert.Throws<InvalidDataException>(() =>
            L2StaticMeshColliderBake.EvaluateActorRule(solid, mesh, null, "MissingPkg.MissingMesh", "Actor1", MakeIndex()));
        StringAssert.Contains("MissingPkg.MissingMesh", ex.Message);
    }

    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public void UseSimple_collision_true_throws_not_supported_error(bool box, bool line, bool karma)
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.SimpleMesh", "Pkg", "SimpleMesh", box, line, karma,
            new[] { new L2Ue2StaticMeshCollisionSlot("mat0", true) });

        var ex = Assert.Throws<NotSupportedException>(() =>
            L2StaticMeshColliderBake.EvaluateActorRule(solid, mesh, null, "Pkg.SimpleMesh", "Actor1", MakeIndex(entry)));
        StringAssert.Contains("UseSimple*Collision not supported yet", ex.Message);
    }

    [Test]
    public void No_slot_with_enable_collision_true_gives_no_collider_and_default_layer()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.NonSolidMesh", "Pkg", "NonSolidMesh", false, false, false,
            new[]
            {
                new L2Ue2StaticMeshCollisionSlot("m0", false),
                new L2Ue2StaticMeshCollisionSlot("m1", false),
                new L2Ue2StaticMeshCollisionSlot("m2", false),
            });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(solid, mesh, null, "Pkg.NonSolidMesh", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.NoCollider, res.Kind);
        Assert.IsNull(res.Mesh);
        Assert.AreEqual("Default", res.LayerName);
    }

    [Test]
    public void All_slots_true_gives_full_render_mesh_and_static_mesh_layer()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.AllSolidMesh", "Pkg", "AllSolidMesh", false, false, false,
            new[]
            {
                new L2Ue2StaticMeshCollisionSlot("m0", true),
                new L2Ue2StaticMeshCollisionSlot("m1", true),
                new L2Ue2StaticMeshCollisionSlot("m2", true),
            });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(solid, mesh, null, "Pkg.AllSolidMesh", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, res.Kind);
        Assert.AreSame(mesh, res.Mesh);
        Assert.AreEqual("StaticMesh", res.LayerName);
    }

    [Test]
    public void Partial_slots_true_builds_solid_subset_from_enabled_submeshes_only_and_static_mesh_layer()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.MixedMesh", "Pkg", "MixedMesh", false, false, false,
            new[]
            {
                new L2Ue2StaticMeshCollisionSlot("bark", true),
                new L2Ue2StaticMeshCollisionSlot("leaf", false),
                new L2Ue2StaticMeshCollisionSlot("root", true),
            });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(
            solid, mesh, new[] { MakeMat("bark"), MakeMat("leaf"), MakeMat("root") }, "Pkg.MixedMesh", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.SolidSubset, res.Kind);
        Assert.AreEqual("StaticMesh", res.LayerName);
        Assert.IsNotNull(res.Mesh);
        _cleanup.Add(res.Mesh);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3, 8, 9, 10, 8, 10, 11 }, res.Mesh.triangles);
    }

    [Test]
    public void Duplicate_ue2_material_slots_merged_by_fbx_map_cleanly_in_order()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var solid = MakeFlags(true, true, true, true, true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.DedupTree", "Pkg", "DedupTree", false, false, false,
            new[]
            {
                new L2Ue2StaticMeshCollisionSlot("bark", true),
                new L2Ue2StaticMeshCollisionSlot("bark", true),
                new L2Ue2StaticMeshCollisionSlot("leaf1", false),
                new L2Ue2StaticMeshCollisionSlot("leaf2", false),
            });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(
            solid, mesh, new[] { MakeMat("renamed_bark"), MakeMat("leaf1"), MakeMat("leaf2") }, "Pkg.DedupTree", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.SolidSubset, res.Kind);
        Assert.AreEqual("StaticMesh", res.LayerName);
        Assert.IsNotNull(res.Mesh);
        _cleanup.Add(res.Mesh);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3 }, res.Mesh.triangles);
    }

    [Test]
    public void Default_collision_index_contains_the_four_lobby_meshes_missing_props_txt()
    {
        var idx = L2Ue2StaticMeshCollisionIndex.Default;
        Assert.IsTrue(idx.TryGet("Oren_Delf_altar.Delf_altar", out var altar));
        Assert.AreEqual(27, altar.Slots.Count);
        Assert.IsTrue(idx.TryGet("Oren_Delf_altar.Delf_altar_frag", out var frag));
        Assert.AreEqual(27, frag.Slots.Count);
        Assert.IsTrue(idx.TryGet("L2_Lobby.lobby_back", out var back));
        Assert.AreEqual(1, back.Slots.Count);
        Assert.IsTrue(back.Slots[0].EnableCollision);
        Assert.IsTrue(idx.TryGet("L2_Lobby.moonplane", out var moon));
        Assert.AreEqual(1, moon.Slots.Count);
        Assert.IsFalse(moon.Slots[0].EnableCollision);
    }
}
