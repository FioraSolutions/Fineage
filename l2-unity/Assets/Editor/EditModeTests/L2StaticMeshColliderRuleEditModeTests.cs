using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Exhaustive unit tests for the UE2 StaticMeshActor + StaticMesh.Materials[].EnableCollision
/// collider and layer rule (PR 2b).
/// </summary>
public sealed class L2StaticMeshColliderRuleEditModeTests
{
    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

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
    public void Mixed_flags_move_true_click_false_assigns_move_only_layer_and_collider()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var mixed = MakeFlags(collideActors: true, blockActors: true, blockPlayers: true, blockZeroExtent: false, blockNonZeroExtent: true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.MeshA", "Pkg", "MeshA", false, false, false,
            new[] { new L2Ue2StaticMeshCollisionSlot("m0", true), new L2Ue2StaticMeshCollisionSlot("m1", true), new L2Ue2StaticMeshCollisionSlot("m2", true) });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(mixed, mesh, null, "Pkg.MeshA", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, res.Kind);
        Assert.AreEqual(L2StaticMeshColliderBake.StaticMeshMoveOnlyLayerName, res.LayerName);
        Assert.AreEqual(L2StaticMeshColliderBake.L2StaticMeshColliderTraceRole.MoveOnly, res.TraceRole);
    }

    [Test]
    public void Mixed_flags_move_false_click_true_assigns_click_only_layer_and_collider()
    {
        Mesh mesh = MakeThreeSubmeshMesh();
        var mixed = MakeFlags(collideActors: true, blockActors: false, blockPlayers: false, blockZeroExtent: true, blockNonZeroExtent: false);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "Pkg.MeshB", "Pkg", "MeshB", false, false, false,
            new[] { new L2Ue2StaticMeshCollisionSlot("m0", true), new L2Ue2StaticMeshCollisionSlot("m1", true), new L2Ue2StaticMeshCollisionSlot("m2", true) });

        var res = L2StaticMeshColliderBake.EvaluateActorRule(mixed, mesh, null, "Pkg.MeshB", "Actor1", MakeIndex(entry));
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, res.Kind);
        Assert.AreEqual(L2StaticMeshColliderBake.StaticMeshClickOnlyLayerName, res.LayerName);
        Assert.AreEqual(L2StaticMeshColliderBake.L2StaticMeshColliderTraceRole.ClickOnly, res.TraceRole);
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

        UnityEngine.TestTools.LogAssert.Expect(
            LogType.Error,
            "[StaticMeshCollider] Actor1 (Pkg.NonSolidMesh): UE2 actor requires MoveAndClick collision but no StaticMesh material slot has EnableCollision=true");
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

    [Test]
    public void Default_collision_index_keeps_SSQ_dungeon_S_catacomb_grates_colliding_and_parses_hasCollisionModel()
    {
        var index = L2Ue2StaticMeshCollisionIndex.Default;
        string[] grateRefs =
        {
            "SSQ_dungeon_S.SSQ_Original.SSQ_Room01_Gate",
            "SSQ_dungeon_S.SSQ_Original.SSQ_Room01_Gatedoor",
            "SSQ_dungeon_S.SSQ_Original.SSQ_Room02_Gate",
            "SSQ_dungeon_S.SSQ_Original.SSQ_Room02_Gatedoor",
            "SSQ_dungeon_S.SSQ_Original.SSQ_Room03_Gatedoor",
            "SSQ_dungeon_S.Broken_SSQ.SSQ_BRoom01_Gate",
            "SSQ_dungeon_S.Broken_SSQ.SSQ_BRoom01_Gatedoor",
        };
        foreach (string grateRef in grateRefs)
        {
            Assert.IsTrue(index.TryGet(grateRef, out var entry), "missing SSQ grate row: " + grateRef);
            Assert.Greater(entry.Slots.Count, 0, "expected slots on " + grateRef);
            foreach (var slot in entry.Slots)
                Assert.IsTrue(slot.EnableCollision, grateRef + " slot '" + slot.MaterialName + "' must keep EnableCollision=true");
        }

        Assert.IsTrue(index.TryGet("Aden_tree_S.aden_castletree.aden_gardentree2", out var treeEntry));
        Assert.IsFalse(treeEntry.HasCollisionModel,
            "aden_gardentree2 only has default KMeshProps Karma data — not a UE2 CollisionModel");

        Assert.IsTrue(index.TryGet("field_deco_S.Dwarf_Grass.Dwarf_grass002", out var grassEntry));
        Assert.IsFalse(grassEntry.HasCollisionModel, "Dwarf_grass002 has no UE2 CollisionModel");
    }

    [Test]
    public void PreWrite_validation_guard_refuses_missing_t3d_flags_and_leaves_prefab_untouched()
    {
        const string tempTile = "_test_prewrite_guard_tmp";
        const string preWriteGuardFixtureAsset =
            "Assets/Editor/EditModeTests/Fixtures/prewrite_guard_missing_flags.txt";
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fixturePath = Path.Combine(projectRoot, preWriteGuardFixtureAsset);
        string tileDir = Path.Combine(projectRoot, L2InterludeMapPaths.TileAssetFolder(tempTile));
        string metaDir = Path.Combine(projectRoot, L2InterludeMapPaths.MetaFolder(tempTile));
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(tempTile);
        string prefabPath = Path.Combine(projectRoot, L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tempTile));
        const string sentinelContent = "%YAML 1.1\n# sentinel untouched StaticMeshes.prefab\n";

        try
        {
            Directory.CreateDirectory(metaDir);
            File.WriteAllText(prefabPath, sentinelContent);
            File.Copy(fixturePath, t3dPath, overwrite: true);

            byte[] beforeBytes = File.ReadAllBytes(prefabPath);

            var ex = Assert.Throws<InvalidDataException>(() =>
                L2TerrainGeneratorTool.GenerateStaticMeshesForMap(tempTile, 0f));
            StringAssert.Contains("pre-write validation failed", ex.Message);
            StringAssert.Contains("missing required t3d collision flag", ex.Message);

            byte[] afterBytes = File.ReadAllBytes(prefabPath);
            CollectionAssert.AreEqual(beforeBytes, afterBytes, "StaticMeshes.prefab must remain completely untouched when pre-write validation fails");

            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("pre-write validation failed"));
            var tracked = L2InterludeTileBakePipeline.RunSingleTileTracked(tempTile, L2InterludeBakeStep.GenerateStaticMeshScene);
            Assert.IsFalse(tracked.success, "RunTracked must fail on missing t3d flags");
            CollectionAssert.AreEqual(beforeBytes, File.ReadAllBytes(prefabPath), "StaticMeshes.prefab must remain untouched after RunTracked refusal");
        }
        finally
        {
            if (Directory.Exists(tileDir))
                Directory.Delete(tileDir, true);
            string tileMeta = tileDir + ".meta";
            if (File.Exists(tileMeta))
                File.Delete(tileMeta);
        }
    }

    static L2Ue2StaticMeshCollisionEntry MakeCollisionModelEntry(string fullRef) =>
        new L2Ue2StaticMeshCollisionEntry(fullRef, "Pkg", fullRef.Substring(fullRef.LastIndexOf('.') + 1),
            false, false, false,
            new[] { new L2Ue2StaticMeshCollisionSlot("MatA", true) },
            hasCollisionModel: true);

    [Test]
    public void PreWrite_validation_requires_committed_collision_model_blob()
    {
        var flags = MakeFlags(true, true, true, true, true);
        var index = MakeIndex(MakeCollisionModelEntry("Pkg.MeshCm"));
        var ex = Assert.Throws<InvalidDataException>(() =>
            L2StaticMeshColliderBake.ValidateTileActorFlagsBeforeWrite("tile", "ActorCm", "Pkg.MeshCm", flags, index));
        StringAssert.Contains("missing collision model blob", ex.Message);

        var off = MakeFlags(false, true, true, true, true);
        Assert.DoesNotThrow(() =>
            L2StaticMeshColliderBake.ValidateTileActorFlagsBeforeWrite("tile", "ActorCmOff", "Pkg.MeshCm", off, index));
    }

    static Mesh LoadFirstMeshFromFbx(string assetPath)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        Assert.IsNotNull(assets, "missing fbx: " + assetPath);
        foreach (UnityEngine.Object o in assets)
        {
            if (o is Mesh mesh && mesh.vertexCount > 0)
                return mesh;
        }

        Assert.Fail("no mesh in fbx: " + assetPath);
        return null;
    }

    static void AssertBoundsNearlyEqual(Bounds expected, Bounds actual, float epsilon)
    {
        Assert.AreEqual(expected.min.x, actual.min.x, epsilon, "bounds min.x");
        Assert.AreEqual(expected.min.y, actual.min.y, epsilon, "bounds min.y");
        Assert.AreEqual(expected.min.z, actual.min.z, epsilon, "bounds min.z");
        Assert.AreEqual(expected.max.x, actual.max.x, epsilon, "bounds max.x");
        Assert.AreEqual(expected.max.y, actual.max.y, epsilon, "bounds max.y");
        Assert.AreEqual(expected.max.z, actual.max.z, epsilon, "bounds max.z");
    }

    [Test]
    public void Orc_pagrio_stone_uses_render_mesh_collider_aligned_to_imported_bounds()
    {
        const string meshRef = "rion_orc_village_s.Orc_Pagrio_StoneImage";
        Mesh render = LoadFirstMeshFromFbx("Assets/Resources/Data/StaticMeshes/Rion_Orc_Village_S/Orc_Pagrio_StoneImage.fbx");
        Assert.IsTrue(L2Ue2StaticMeshCollisionIndex.Default.TryGet(meshRef, out var entry));
        Assert.IsFalse(entry.HasCollisionModel, "retail mesh has KMeshProps only, not a child collision UModel");
        Assert.IsFalse(L2StaticMeshCollisionModelMesh.TryLoad(meshRef, out _),
            "wrong package-level Model/Polys must not produce a .l2cm for this mesh");

        var resolved = L2StaticMeshColliderBake.ResolveColliderMesh(render, null, "StaticMeshActor141", entry);
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, resolved.Kind);
        Assert.AreSame(render, resolved.Mesh);
        AssertBoundsNearlyEqual(render.bounds, resolved.Mesh.bounds, 0.001f);

        var flags = MakeFlags(true, true, true, true, true);
        var evaluated = L2StaticMeshColliderBake.EvaluateActorRule(
            flags, render, null, meshRef, "18_14/StaticMeshActor141", L2Ue2StaticMeshCollisionIndex.Default);
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, evaluated.Kind);
        AssertBoundsNearlyEqual(render.bounds, evaluated.Mesh.bounds, 0.001f);
    }

    [Test]
    public void Aden_gardentree2_has_no_authored_collision_model_blob_or_wayward_hull()
    {
        const string meshRef = "Aden_tree_S.aden_castletree.aden_gardentree2";
        Assert.IsTrue(L2Ue2StaticMeshCollisionIndex.Default.TryGet(meshRef, out var entry));
        Assert.IsFalse(entry.HasCollisionModel);
        foreach (var slot in entry.Slots)
            Assert.IsFalse(slot.EnableCollision);
        Assert.IsFalse(L2StaticMeshCollisionModelMesh.TryLoad(meshRef, out _));

        // Retail UE bounds (aden_gardentree2.usx StaticMesh): approx ±40uu on X/Z; former wrong
        // package-level Model4/Polys7 quad sat near UE Y=5622 outside this AABB.
        var stubRender = MakeThreeSubmeshMesh();
        var resolved = L2StaticMeshColliderBake.ResolveColliderMesh(stubRender, null, "tree", entry);
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.NoCollider, resolved.Kind);
    }

    [Test]
    public void PreWrite_validation_passes_for_orc_pagrio_stone_on_18_14_mesh_ref()
    {
        var flags = MakeFlags(true, true, true, true, true);
        Assert.DoesNotThrow(() =>
            L2StaticMeshColliderBake.ValidateTileActorFlagsBeforeWrite(
                "18_14",
                "StaticMeshActor141",
                "rion_orc_village_s.Orc_Pagrio_StoneImage",
                flags,
                L2Ue2StaticMeshCollisionIndex.Default));
    }

    [Test]
    public void Default_collision_index_marks_no_interlude_static_mesh_with_collision_model()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2Ue2StaticMeshCollisionIndex.RelativeStreamingAssetsPath);
        var marked = new List<string>();
        foreach (string line in File.ReadAllLines(path).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            string[] cols = line.Split('\t');
            if (cols.Length > 6 && cols[6] == "1") marked.Add(cols[0]);
        }
        Assert.IsEmpty(marked,
            "Interlude retail StaticMeshes have no child UModel collision hulls; KMeshProps defaults must not set hasCollisionModel");
    }

    [Test]
    public void PreWrite_validation_throws_when_tile_t3d_is_missing()
    {
        var ex = Assert.Throws<FileNotFoundException>(() =>
            L2TerrainGeneratorTool.ValidateTileStaticMeshT3dBeforeWrite("_no_such_tile_prewrite_guard"));
        StringAssert.Contains("missing t3d", ex.Message);
    }

    [Test]
    public void ValidateTileActorFlagsBeforeWrite_does_not_throw_on_mixed_flags_in_fixture()
    {
        var flags = MakeFlags(collideActors: true, blockActors: true, blockPlayers: true, blockZeroExtent: false, blockNonZeroExtent: true);
        var entry = new L2Ue2StaticMeshCollisionEntry(
            "field_deco_S.Dwarf_Grass.Dwarf_grass002", "field_deco_S", "Dwarf_grass002", false, false, false,
            new[] { new L2Ue2StaticMeshCollisionSlot("mat", true) });
        Assert.DoesNotThrow(() =>
            L2StaticMeshColliderBake.ValidateTileActorFlagsBeforeWrite(
                "_fixture", "StaticMeshActorMoveOnly0", "field_deco_S.Dwarf_Grass.Dwarf_grass002", flags, MakeIndex(entry)));
    }

    [Test]
    public void WorldPointerBlockerMask_includes_click_only_excludes_move_only()
    {
        Assert.IsTrue(WorldPointerBlockerMask.TryGetMask(out LayerMask mask));
        int clickOnly = L2InterludePhysicsLayers.Bit(L2InterludePhysicsLayers.StaticMeshClickOnlyName);
        int moveOnly = L2InterludePhysicsLayers.Bit(L2InterludePhysicsLayers.StaticMeshMoveOnlyName);
        Assert.AreNotEqual(0, clickOnly);
        Assert.AreNotEqual(0, moveOnly);
        Assert.AreNotEqual(0, mask.value & clickOnly);
        Assert.AreEqual(0, mask.value & moveOnly);
    }

    [Test]
    public void Mixed_flag_tile_validate_fixture()
    {
        const string tempTile = "_test_prewrite_mixed_flags_tmp";
        const string fixtureAsset = "Assets/Editor/EditModeTests/Fixtures/prewrite_guard_mixed_flags.txt";
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fixturePath = Path.Combine(projectRoot, fixtureAsset);
        string metaDir = Path.Combine(projectRoot, L2InterludeMapPaths.MetaFolder(tempTile));
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(tempTile);
        string tileDir = Path.Combine(projectRoot, L2InterludeMapPaths.TileAssetFolder(tempTile));

        try
        {
            Directory.CreateDirectory(metaDir);
            File.Copy(fixturePath, t3dPath, overwrite: true);
            Assert.DoesNotThrow(() => L2TerrainGeneratorTool.ValidateTileStaticMeshT3dBeforeWrite(tempTile));
        }
        finally
        {
            if (Directory.Exists(tileDir))
                Directory.Delete(tileDir, true);
            string tileMeta = tileDir + ".meta";
            if (File.Exists(tileMeta))
                File.Delete(tileMeta);
        }
    }
}
