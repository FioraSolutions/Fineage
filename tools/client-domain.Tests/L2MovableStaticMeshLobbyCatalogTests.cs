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
    public void Lobby_movable_bytes_round_trip_matches_catalog_fields()
    {
        string root = RepoRoot();
        var catalog = L2MovableStaticMeshCatalog.FromLobbyDump(root);
        string bytesPath = Path.Combine(
            root, "l2-unity", "Assets", "Resources", "Data", "Maps", "l2_lobby", "l2_lobby_MovableStaticMesh.bytes");
        Assert.True(File.Exists(bytesPath));

        Assert.True(L2MovableStaticMeshArchive.TryRead(File.ReadAllBytes(bytesPath), out L2MovableStaticMeshArchive.ReadResult parsed));
        Assert.Equal(9, parsed.Records.Count);

        foreach (L2MovableStaticMeshRecord expected in catalog.OrderBy(r => r.ActorName))
        {
            L2MovableStaticMeshRecord actual = parsed.Records.Single(r => r.ActorName == expected.ActorName);
            Assert.Equal(expected.MeshRef, actual.MeshRef);
            Assert.Equal(expected.LocationUu.x, actual.LocationUu.x);
            Assert.Equal(expected.LocationUu.y, actual.LocationUu.y);
            Assert.Equal(expected.LocationUu.z, actual.LocationUu.z);
            Assert.Equal(expected.HasRotation, actual.HasRotation);
            Assert.Equal(expected.RotationUu.Pitch, actual.RotationUu.Pitch);
            Assert.Equal(expected.RotationUu.Yaw, actual.RotationUu.Yaw);
            Assert.Equal(expected.RotationUu.Roll, actual.RotationUu.Roll);
            Assert.Equal(expected.DrawScale, actual.DrawScale);
            Assert.Equal(expected.HasDrawScale3D, actual.HasDrawScale3D);
            Assert.Equal(expected.DrawScale3D.x, actual.DrawScale3D.x);
            Assert.Equal(expected.DrawScale3D.y, actual.DrawScale3D.y);
            Assert.Equal(expected.DrawScale3D.z, actual.DrawScale3D.z);
            Assert.Equal(expected.RotatorRate.Pitch, actual.RotatorRate.Pitch);
            Assert.Equal(expected.RotatorRate.Yaw, actual.RotatorRate.Yaw);
            Assert.Equal(expected.RotatorRate.Roll, actual.RotatorRate.Roll);
            Assert.Equal(expected.RotatorMax.Pitch, actual.RotatorMax.Pitch);
            Assert.Equal(expected.RotatorMax.Yaw, actual.RotatorMax.Yaw);
            Assert.Equal(expected.RotatorMax.Roll, actual.RotatorMax.Roll);
            Assert.Equal(expected.AccelRatio.PitchTime, actual.AccelRatio.PitchTime);
            Assert.Equal(expected.AccelRatio.YawTime, actual.AccelRatio.YawTime);
            Assert.Equal(expected.AccelRatio.RollTime, actual.AccelRatio.RollTime);
            Assert.Equal(expected.PhaseOffsetSeconds, actual.PhaseOffsetSeconds);
        }
    }

    [Fact]
    public void Corrupt_L2MS_bytes_surface_an_error_from_TryRead()
    {
        Assert.False(L2MovableStaticMeshArchive.TryRead(new byte[] { (byte)'L', (byte)'M', 1 }, out L2MovableStaticMeshArchive.ReadResult parsed));
        Assert.False(string.IsNullOrEmpty(parsed.Error));
    }

    [Fact]
    public void Input_gap_message_uses_tile_id_not_package_name()
    {
        string root = RepoRoot();
        L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, "l2_lobby");
        Assert.Equal("l2_lobby", inputs.TileId);
    }
}