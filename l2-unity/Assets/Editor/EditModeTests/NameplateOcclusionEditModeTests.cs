using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class NameplateOcclusionEditModeTests
{
    [Test]
    public void Clear_line_of_sight_when_no_hit()
    {
        Assert.IsTrue(L2NameplateOcclusionDecision.IsHeadAnchorVisible(
            hitDistanceMeters: 0f,
            anchorDistanceMeters: 12f,
            hitCollider: null,
            ownerRoot: null));
    }

    [Test]
    public void Occluded_when_hit_is_closer_than_anchor()
    {
        var wall = new GameObject("wall");
        var cap = wall.AddComponent<CapsuleCollider>();
        try
        {
            Assert.IsFalse(L2NameplateOcclusionDecision.IsHeadAnchorVisible(
                hitDistanceMeters: 4f,
                anchorDistanceMeters: 10f,
                hitCollider: cap,
                ownerRoot: null));
        }
        finally
        {
            Object.DestroyImmediate(wall);
        }
    }

    [Test]
    public void Ignores_owner_collider_at_same_depth()
    {
        var owner = new GameObject("owner");
        var body = owner.AddComponent<CapsuleCollider>();
        try
        {
            Assert.IsTrue(L2NameplateOcclusionDecision.IsHeadAnchorVisible(
                hitDistanceMeters: 9.9f,
                anchorDistanceMeters: 10f,
                hitCollider: body,
                ownerRoot: owner.transform));
        }
        finally
        {
            Object.DestroyImmediate(owner);
        }
    }

    [Test]
    public void Cached_occlusion_hides_multiple_entries_without_enumeration_mutation()
    {
        L2NameplateOcclusionRefresh.ClearAll();

        var camGo = new GameObject("nameplate-cam");
        var camera = camGo.AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 1f, -8f);
        camera.transform.LookAt(new Vector3(0f, 1f, 0f));

        var targetA = new GameObject("npc-a");
        var targetB = new GameObject("npc-b");
        var targetC = new GameObject("npc-c");
        targetA.transform.position = new Vector3(-1f, 1f, 2f);
        targetB.transform.position = new Vector3(0f, 1f, 2f);
        targetC.transform.position = new Vector3(1f, 1f, 2f);

        int frame = Time.frameCount;
        Vector3 anchorA = targetA.transform.position;
        Vector3 anchorB = targetB.transform.position;
        Vector3 anchorC = targetC.transform.position;
        L2NameplateOcclusionRefresh.NoteCameraFrame(camera, frame);
        L2NameplateOcclusionRefresh.MarkProbed(11, frame, anchorA, headVisible: false);
        L2NameplateOcclusionRefresh.MarkProbed(12, frame, anchorB, headVisible: false);
        L2NameplateOcclusionRefresh.MarkProbed(13, frame, anchorC, headVisible: true);

        var entries = new Dictionary<int, NameplateEntry>
        {
            { 11, new NameplateEntry { Id = 11, Target = targetA.transform, Visible = true } },
            { 12, new NameplateEntry { Id = 12, Target = targetB.transform, Visible = true } },
            { 13, new NameplateEntry { Id = 13, Target = targetC.transform, Visible = true } },
        };

        try
        {
            Assert.DoesNotThrow(() =>
                L2NameplateOcclusionBatch.ApplyHeadOcclusion(entries, camera, 0, null));
            Assert.IsFalse(entries[11].Visible, "cached occluded entry 11");
            Assert.IsFalse(entries[12].Visible, "cached occluded entry 12");
            Assert.IsTrue(entries[13].Visible, "cached visible entry 13");
        }
        finally
        {
            Object.DestroyImmediate(targetC);
            Object.DestroyImmediate(targetB);
            Object.DestroyImmediate(targetA);
            Object.DestroyImmediate(camGo);
            L2NameplateOcclusionRefresh.ClearAll();
        }
    }

    [Test]
    public void Offscreen_hide_does_not_mutate_the_roster_during_enumeration()
    {
        var camGo = new GameObject("nameplate-cam");
        var camera = camGo.AddComponent<Camera>();
        var target = new GameObject("offscreen");
        target.transform.position = new Vector3(0f, -100f, 0f);
        var entries = new Dictionary<int, NameplateEntry>
        {
            {
                7,
                new NameplateEntry
                {
                    Id = 7,
                    Target = target.transform,
                    Visible = true,
                }
            }
        };

        try
        {
            Assert.DoesNotThrow(() =>
                L2NameplateOcclusionBatch.ApplyHeadOcclusion(entries, camera, 0, null));
            Assert.IsFalse(entries[7].Visible);
        }
        finally
        {
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(camGo);
        }
    }

    [Test]
    public void Required_physics_layers_exist()
    {
        Assert.IsTrue(L2NameplateOcclusionMask.TryGetMask(out LayerMask mask));
        Assert.Greater(mask.value, 0);
    }

    [Test]
    public void Occlusion_mask_excludes_EntityClick_pick_triggers()
    {
        int entityClick = LayerMask.NameToLayer("EntityClick");
        Assert.GreaterOrEqual(entityClick, 0, "Physics layer EntityClick is missing");

        Assert.IsTrue(L2NameplateOcclusionMask.TryGetMask(out LayerMask mask));
        Assert.AreEqual(0, mask.value & (1 << entityClick), "EntityClick triggers must not occlude nameplates (#3048)");
    }

    // #1987: a rebake put every tile terrain on Default, so the camera→head ray never met the ground. The bake sets
    // the layer now (L2TerrainLayerContract) and this test keeps the committed prefabs on the same contract.
    [Test]
    public void Every_map_tile_ground_is_on_the_terrain_layer()
    {
        int terrain = LayerMask.NameToLayer("Terrain");
        Assert.GreaterOrEqual(terrain, 0, "Physics layer 'Terrain' is missing from TagManager.asset");

        string maps = System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources/Data/Maps");
        Assert.IsTrue(System.IO.Directory.Exists(maps), "missing " + maps);

        int checkedTiles = 0;
        foreach (string tileDir in System.IO.Directory.GetDirectories(maps))
        {
            string tile = System.IO.Path.GetFileName(tileDir);
            if (!System.Text.RegularExpressions.Regex.IsMatch(tile, @"^\d+_\d+$"))
                continue;
            string prefab = System.IO.Path.Combine(tileDir, tile + ".prefab");
            if (!System.IO.File.Exists(prefab))
                continue;
            string text = System.IO.File.ReadAllText(prefab);
            if (!text.Contains("MeshCollider:") && !text.Contains("TerrainCollider:"))
                continue;

            int layer = RootGameObjectLayer(text);
            Assert.AreEqual(terrain, layer,
                tile + " ground is on layer " + layer + " (" + LayerMask.LayerToName(layer) + "), not Terrain");
            checkedTiles++;
        }

        Assert.Greater(checkedTiles, 30, "expected the Interlude world tiles to be checked");
    }

    /// <summary>Layer of the prefab's root GameObject (the first GameObject document in the file).</summary>
    static int RootGameObjectLayer(string prefabText)
    {
        string[] lines = prefabText.Split('\n');
        bool inGameObject = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.StartsWith("--- !u!", System.StringComparison.Ordinal))
                inGameObject = line.StartsWith("--- !u!1 &", System.StringComparison.Ordinal);
            else if (inGameObject && line.StartsWith("  m_Layer: ", System.StringComparison.Ordinal))
                return int.Parse(line.Substring("  m_Layer: ".Length).Trim());
        }

        Assert.Fail("prefab has no root GameObject layer");
        return -1;
    }

    /// <summary>
    /// #1987 follow-up: ShaderLab's ZTest is semantic — Unity maps LEqual to the native compare the bound depth
    /// buffer needs, so choosing GreaterEqual by hand on a reversed-Z platform inverted it a second time and kept
    /// only depth values behind the world. Every platform must ask for the plain semantic near test.
    /// </summary>
    [Test]
    public void Nameplate_depth_compare_stays_the_semantic_near_test()
    {
        Assert.AreEqual(
            UnityEngine.Rendering.CompareFunction.LessEqual,
            L2NameplateScreenBatch.DepthCompareFunction,
            "ShaderLab flips LEqual itself on reversed-Z; a manual GreaterEqual flips it again and hides clear-view names");
    }

    [Test]
    public void Nameplate_clip_z_matches_the_platform_projection()
    {
        var camGo = new GameObject("nameplate-depth-cam");
        try
        {
            Camera camera = camGo.AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.transform.LookAt(Vector3.zero);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 500f;

            // A point on the axis inside the frustum: its device depth must land inside the buffer's [0,1] range and
            // must order nearer points ahead of farther ones for whatever compare the platform needs.
            float near = L2NameplateScreenBatch.ClipNdcZ(camera, new Vector3(0f, 0f, -5f));
            float far = L2NameplateScreenBatch.ClipNdcZ(camera, new Vector3(0f, 0f, 5f));

            Assert.That(near, Is.InRange(0f, 1f));
            Assert.That(far, Is.InRange(0f, 1f));
            bool nearerIsGreater = SystemInfo.usesReversedZBuffer;
            Assert.AreEqual(nearerIsGreater, near > far,
                "clip z order does not match the platform depth convention");
        }
        finally
        {
            Object.DestroyImmediate(camGo);
        }
    }
}