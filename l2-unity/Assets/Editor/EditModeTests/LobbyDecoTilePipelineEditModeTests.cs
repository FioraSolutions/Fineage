using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// PR A2 (#2788): additive l2_lobby uses the same terrain-corner and <c>_Deco.bytes</c> bind as streamed tiles.
/// </summary>
public sealed class LobbyDecoTilePipelineEditModeTests
{
    const string LobbyTile = "l2_lobby";

    static readonly string[] RemovedLobbyDecoGuids =
    {
        "dd514506d9e68d44f858bb37b7eaca01", // DecoLayer.prefab
        "6d8e91aa6d4f4124995ce77f497e6223", // l2_lobby_DecoInstances.asset
        "730dfbcdfc0053845850280ba68e074f", // l2_lobby_DecoLayer.prefab
    };

    [Test]
    public void Lobby_deco_archive_resolves_through_shared_helper()
    {
        string path = MapTilePrefabInstantiationOrder.DecoBytesResourcePath(LobbyTile);
        TextAsset archive = MapTileDecoBytesBinding.LoadArchive(LobbyTile);
        Assert.IsNotNull(archive, "missing Resources/" + path);
        Assert.Greater(archive.bytes.Length, 64, "l2_lobby_Deco.bytes should be a baked archive");
        Assert.AreEqual(LobbyTile + MapTilePrefabInstantiationOrder.DecoArchiveSuffix, MapTileDecoBytesBinding.DecoChildName(LobbyTile));
    }

    [Test]
    public void Lobby_terrain_corner_matches_terraininfo_unity_corner()
    {
        Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(LobbyTile);
        Assert.AreEqual(4525.105f, corner.x, 0.05f, "lobby terrain min X (Unity)");
        Assert.AreEqual(-468.11432f, corner.z, 0.05f, "lobby terrain min Z (Unity)");
    }

    [Test]
    public void Bound_scene_registry_is_idempotent_until_release()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        int handle = scene.handle;
        try
        {
            Assert.IsTrue(MapTileBoundSceneRegistry.TryClaimSceneBind(scene), "first claim");
            Assert.IsTrue(MapTileBoundSceneRegistry.IsSceneBound(scene));
            Assert.IsFalse(MapTileBoundSceneRegistry.TryClaimSceneBind(scene), "second claim on same handle");

            MapTileBoundSceneRegistry.ReleaseSceneBind(scene);
            Assert.IsFalse(MapTileBoundSceneRegistry.IsSceneBound(scene));
            Assert.IsTrue(MapTileBoundSceneRegistry.TryClaimSceneBind(scene), "claim after release");
        }
        finally
        {
            MapTileBoundSceneRegistry.ReleaseSceneBind(scene);
            EditorSceneManager.CloseScene(scene, removeScene: true);
            Assert.IsFalse(MapTileBoundSceneRegistry.IsSceneBound(new Scene { handle = handle }));
        }
    }

    [Test]
    public void ReleaseSceneBind_removes_handle_when_scene_is_no_longer_valid()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        int handle = scene.handle;
        Assert.IsTrue(MapTileBoundSceneRegistry.TryClaimSceneBind(scene));
        EditorSceneManager.CloseScene(scene, removeScene: true);
        MapTileBoundSceneRegistry.ReleaseSceneBind(new Scene { handle = handle });
        Assert.IsFalse(MapTileBoundSceneRegistry.IsSceneBound(new Scene { handle = handle }));
    }

    [Test]
    public void Deco_bytes_bind_is_idempotent_under_one_parent()
    {
        var parent = new GameObject("tile_root");
        try
        {
            Assert.IsTrue(MapTileDecoBytesBinding.EnsureInstancedDeco(LobbyTile, parent.transform, out GameObject first));
            Assert.IsNotNull(first);
            Assert.AreEqual(1, CountDecoChildren(parent.transform));

            Assert.IsTrue(MapTileDecoBytesBinding.EnsureInstancedDeco(LobbyTile, parent.transform, out GameObject second));
            Assert.AreSame(first, second);
            Assert.AreEqual(1, CountDecoChildren(parent.transform));
        }
        finally
        {
            Object.DestroyImmediate(parent);
        }
    }

    [Test]
    public void World_draw_matrix_ignores_parent_transform_at_lobby_terrain_offset()
    {
        var terrainParent = new GameObject("l2_lobby");
        terrainParent.transform.position = new Vector3(4525.105f, -309.01617f, -468.11432f);
        var decoHost = new GameObject("l2_lobby_Deco");
        decoHost.transform.SetParent(terrainParent.transform, false);

        Vector3 groundPoint = new Vector3(5000f, 12.5f, -450f);
        Matrix4x4 world = L2DecoInstancedRenderer.ComposeWorldDrawMatrix(
            groundPoint,
            yawDegrees: 30f,
            unityScale: Vector3.one,
            slotLocal: Matrix4x4.identity,
            alignToTerrain: false,
            groundNormal: Vector3.up);

        Vector3 drawn = world.GetColumn(3);
        Assert.AreEqual(groundPoint.x, drawn.x, 1e-3f);
        Assert.AreEqual(groundPoint.y, drawn.y, 1e-3f);
        Assert.AreEqual(groundPoint.z, drawn.z, 1e-3f);
        Assert.AreNotEqual(
            decoHost.transform.position.x,
            drawn.x,
            1f,
            "draw matrix must not pick up parent terrain offset");
    }

    [Test]
    public void Lobby_archive_spawn_unity_xz_matches_compose_world_draw_xz()
    {
        TextAsset archive = MapTileDecoBytesBinding.LoadArchive(LobbyTile);
        Assert.IsNotNull(archive);
        Assert.IsTrue(L2DecoLayerArchive.TryRead(archive.bytes, out L2DecoTileFile tile, out string error), error);

        var spawned = new List<L2DecoInstance>();
        bool found = false;
        for (int layer = 0; layer < tile.Layers.Length && !found; layer++)
        {
            for (int sy = 0; sy < 8 && !found; sy++)
            {
                for (int sx = 0; sx < 8 && !found; sx++)
                {
                    spawned.Clear();
                    L2DecoGenerator.AppendSector(tile, layer, sx, sy, spawned);
                    if (spawned.Count == 0)
                        continue;
                    L2DecoInstance inst = spawned[0];
                    Matrix4x4 world = L2DecoInstancedRenderer.ComposeWorldDrawMatrix(
                        new Vector3(inst.UnityX, 0f, inst.UnityZ),
                        inst.YawDegrees,
                        new Vector3(inst.UnityScaleX, inst.UnityScaleY, inst.UnityScaleZ),
                        Matrix4x4.identity,
                        alignToTerrain: false,
                        groundNormal: Vector3.up);
                    Vector3 xz = world.GetColumn(3);
                    Assert.AreEqual(inst.UnityX, xz.x, 0.5f);
                    Assert.AreEqual(inst.UnityZ, xz.z, 0.5f);
                    found = true;
                }
            }
        }

        Assert.IsTrue(found, "expected at least one lobby deco instance in archive sectors");
    }

    [Test]
    public void Instanced_deco_uses_deco_physics_layer_visible_to_baked_lobby_cameras()
    {
        int decoLayer = LayerMask.NameToLayer("Deco");
        Assert.GreaterOrEqual(decoLayer, 0);
        Assert.LessOrEqual(decoLayer, 16, "Deco layer must be in baked CharSelect mask layers 0–16");
        Assert.AreNotEqual(0, (131071 | (1 << 18)) & (1 << decoLayer));
    }

    static int CountDecoChildren(Transform parent)
    {
        int count = 0;
        string name = MapTileDecoBytesBinding.DecoChildName(LobbyTile);
        for (int i = 0; i < parent.childCount; i++)
        {
            if (parent.GetChild(i).name == name)
                count++;
        }

        return count;
    }

    [Test]
    public void Obsolete_lobby_deco_assets_have_no_guid_references_in_yaml_assets()
    {
        string assets = Application.dataPath;
        var hits = new List<string>();
        foreach (string file in Directory.EnumerateFiles(assets, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(file);
            if (ext != ".unity" && ext != ".prefab" && ext != ".asset" && ext != ".mat")
                continue;
            if (ext == ".asset" && file.Contains("/Animations/", System.StringComparison.Ordinal))
                continue;

            string text;
            try
            {
                text = File.ReadAllText(file);
            }
            catch (IOException)
            {
                continue;
            }

            for (int g = 0; g < RemovedLobbyDecoGuids.Length; g++)
            {
                if (text.Contains(RemovedLobbyDecoGuids[g]))
                    hits.Add(RemovedLobbyDecoGuids[g] + " in " + file.Substring(assets.Length));
            }
        }

        if (hits.Count > 0)
            Assert.Fail("obsolete lobby deco GUID still referenced:\n" + string.Join("\n", hits));
    }
}