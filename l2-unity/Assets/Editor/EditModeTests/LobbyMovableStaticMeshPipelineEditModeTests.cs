using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PR A3 (#2788): additive l2_lobby spawns <c>MovableStaticMeshActor</c> from <c>_MovableStaticMesh.bytes</c>
/// as static placements (UE2 swing deferred until Engine.dll is verified).
/// </summary>
public sealed class LobbyMovableStaticMeshPipelineEditModeTests
{
    const string LobbyTile = "l2_lobby";

    [Test]
    public void Lobby_movable_archive_resolves_through_shared_helper()
    {
        TextAsset archive = MapTileMovableStaticMeshBinding.LoadArchive(LobbyTile);
        Assert.IsNotNull(archive, "missing Resources/" + MapTileMovableStaticMeshBinding.ArchiveResourcePath(LobbyTile));
        Assert.IsTrue(L2MovableStaticMeshArchive.TryRead(archive.bytes, out L2MovableStaticMeshArchive.ReadResult parsed));
        Assert.AreEqual(9, parsed.Records.Count);
    }

    [Test]
    public void Movable_bind_is_idempotent_under_one_parent()
    {
        var parent = new GameObject("tile_root");
        try
        {
            Assert.IsTrue(MapTileMovableStaticMeshBinding.EnsureSpawned(LobbyTile, parent.transform, out GameObject first));
            Assert.IsNotNull(first);
            int childCount = parent.transform.Cast<Transform>().Count(t => t.name == MapTileMovableStaticMeshBinding.ChildName(LobbyTile));
            Assert.AreEqual(1, childCount);

            Assert.IsTrue(MapTileMovableStaticMeshBinding.EnsureSpawned(LobbyTile, parent.transform, out GameObject second));
            Assert.AreSame(first, second);
        }
        finally
        {
            Object.DestroyImmediate(parent);
        }
    }

    [Test]
    public void Destroying_bind_host_removes_spawned_actors_from_hierarchy()
    {
        var parent = new GameObject("tile_root");
        try
        {
            Assert.IsTrue(MapTileMovableStaticMeshBinding.EnsureSpawned(LobbyTile, parent.transform, out GameObject host));
            Assert.Greater(host.transform.childCount, 0);
            Object.DestroyImmediate(host);
            Assert.AreEqual(0, parent.transform.childCount);
        }
        finally
        {
            Object.DestroyImmediate(parent);
        }
    }
}