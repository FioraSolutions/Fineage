using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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

    [TearDown]
    public void TearDown()
    {
        var probe = SceneManager.CreateScene("LobbyDecoTilePipelineEditModeTests_probe");
        MapTileBoundSceneRegistry.ReleaseSceneBind(probe);
    }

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
        Scene scene = SceneManager.CreateScene("MapTileBoundSceneRegistry_idempotent");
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
            if (scene.isLoaded)
                SceneManager.UnloadSceneAsync(scene);
        }
    }

    [UnityTest]
    public IEnumerator Bound_scene_registry_clears_on_scene_unload()
    {
        Scene scene = SceneManager.CreateScene("MapTileBoundSceneRegistry_unload");
        Assert.IsTrue(MapTileBoundSceneRegistry.TryClaimSceneBind(scene));
        Assert.IsTrue(MapTileBoundSceneRegistry.IsSceneBound(scene));

        AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
        Assert.IsNotNull(unload);
        while (!unload.isDone)
            yield return null;

        Assert.IsFalse(MapTileBoundSceneRegistry.IsSceneBound(scene));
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
    public void Obsolete_lobby_deco_assets_have_no_guid_references_under_Assets()
    {
        string assets = Application.dataPath;
        var hits = new List<string>();
        foreach (string guid in RemovedLobbyDecoGuids)
        {
            foreach (string file in Directory.EnumerateFiles(assets, "*.*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta"))
                    continue;
                string ext = Path.GetExtension(file);
                if (ext == ".cs")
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

                if (text.Contains(guid))
                    hits.Add(guid + " in " + file.Substring(assets.Length));
            }
        }

        if (hits.Count > 0)
            Assert.Fail("obsolete lobby deco GUID still referenced:\n" + string.Join("\n", hits));
    }
}