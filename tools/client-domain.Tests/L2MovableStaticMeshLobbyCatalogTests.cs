using System.IO;
using System.Linq;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshLobbyCatalogTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref", "world")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found");
    }

    [Fact]
    public void Lobby_dump_has_nine_movable_static_meshes_with_expected_assets()
    {
        string root = RepoRoot();
        var records = L2MovableStaticMeshCatalog.FromLobbyDump(root);
        Assert.Equal(9, records.Count);

        Assert.Equal(8, records.Count(r => r.MeshRef.Contains("Primitive_INDeco_Long003", System.StringComparison.Ordinal)));
        Assert.Equal(1, records.Count(r => r.MeshRef.Contains("Primitive_InDecotree002", System.StringComparison.Ordinal)));

        foreach (L2MovableStaticMeshRecord record in records)
        {
            Assert.False(string.IsNullOrWhiteSpace(record.ActorName));
            string path = record.ResourcesMeshPath;
            Assert.False(string.IsNullOrWhiteSpace(path));
            string fbx = Path.Combine(root, "l2-unity", "Assets", "Resources", path + ".fbx");
            Assert.True(File.Exists(fbx), "missing mesh for " + record.ActorName + " at " + fbx);
        }
    }

    [Fact]
    public void Lobby_movable_bytes_round_trip_matches_catalog()
    {
        string root = RepoRoot();
        var catalog = L2MovableStaticMeshCatalog.FromLobbyDump(root);
        string bytesPath = Path.Combine(
            root, "l2-unity", "Assets", "Resources", "Data", "Maps", "l2_lobby", "l2_lobby_MovableStaticMesh.bytes");
        Assert.True(File.Exists(bytesPath));

        Assert.True(L2MovableStaticMeshArchive.TryRead(File.ReadAllBytes(bytesPath), out L2MovableStaticMeshArchive.ReadResult parsed));
        Assert.Equal(9, parsed.Records.Count);
        Assert.Equal(
            catalog.Select(r => r.ActorName).OrderBy(n => n),
            parsed.Records.Select(r => r.ActorName).OrderBy(n => n));
    }
}