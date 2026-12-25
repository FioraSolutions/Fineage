using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshArchiveVersionTests
{
    static L2MovableStaticMeshRecord Sample(float px, float py, float pz) => new L2MovableStaticMeshRecord
    {
        ActorName = "MovableStaticMeshActor0",
        MeshRef = "Primitive_INDeco_Long003",
        LocationUu = new UnityEngine.Vector3(10f, 20f, 30f),
        HasRotation = true,
        RotationUu = new L2UeRotatorInt { Pitch = 1, Yaw = 2, Roll = 3 },
        DrawScale = 1.5f,
        RotatorRate = new L2UeRotatorInt { Pitch = 0, Yaw = 0, Roll = 100 },
        RotatorMax = new L2UeRotatorInt { Pitch = 0, Yaw = 0, Roll = 500 },
        PrePivotUu = new UnityEngine.Vector3(px, py, pz),
    };

    [Fact]
    public void Write_emits_v2_and_round_trips_PrePivotUu()
    {
        byte[] bytes = L2MovableStaticMeshArchive.Write(new List<L2MovableStaticMeshRecord> { Sample(0f, 0f, 3000f) });
        Assert.Equal(2, System.BitConverter.ToInt32(bytes, 4));
        Assert.Equal(2, L2MovableStaticMeshArchive.Version);

        Assert.True(L2MovableStaticMeshArchive.TryRead(bytes, out var parsed), parsed.Error);
        Assert.Equal(2, parsed.Version);
        Assert.True(parsed.HasPrePivot);
        L2MovableStaticMeshRecord r = Assert.Single(parsed.Records);
        Assert.True(r.HasPrePivot);
        Assert.True(L2MovableStaticMeshSway.CanSway(r));
        Assert.Equal("MovableStaticMeshActor0", r.ActorName);
        Assert.Equal(1.5f, r.DrawScale);
        Assert.Equal(100, r.RotatorRate.Roll);
        Assert.Equal(0f, r.PrePivotUu.x);
        Assert.Equal(0f, r.PrePivotUu.y);
        Assert.Equal(3000f, r.PrePivotUu.z);
    }

    [Fact]
    public void V1_archive_without_PrePivot_still_reads_with_zero_PrePivot()
    {
        byte[] v2 = L2MovableStaticMeshArchive.Write(new List<L2MovableStaticMeshRecord> { Sample(0f, 0f, 3000f), Sample(1f, 2f, 3f) });
        // v1 record = v2 record minus the trailing 3 PrePivot floats.
        var v1 = new List<byte>();
        v1.AddRange(v2.Take(4));
        v1.AddRange(System.BitConverter.GetBytes(1));
        v1.AddRange(v2.Skip(8).Take(4));
        int recordLen = (v2.Length - 12) / 2;
        for (int i = 0; i < 2; i++)
            v1.AddRange(v2.Skip(12 + i * recordLen).Take(recordLen - 12));

        Assert.True(L2MovableStaticMeshArchive.TryRead(v1.ToArray(), out var parsed), parsed.Error);
        Assert.Equal(1, parsed.Version);
        Assert.False(parsed.HasPrePivot);
        Assert.Equal(2, parsed.Records.Count);
        foreach (L2MovableStaticMeshRecord r in parsed.Records)
        {
            Assert.Equal("MovableStaticMeshActor0", r.ActorName);
            Assert.Equal("Primitive_INDeco_Long003", r.MeshRef);
            Assert.Equal(30f, r.LocationUu.z);
            Assert.Equal(500, r.RotatorMax.Roll);
            Assert.Equal(0f, r.PrePivotUu.x);
            Assert.Equal(0f, r.PrePivotUu.y);
            Assert.Equal(0f, r.PrePivotUu.z);
            Assert.False(r.HasPrePivot);
            Assert.False(L2MovableStaticMeshSway.CanSway(r));
        }
    }

    [Fact]
    public void Unknown_version_is_rejected()
    {
        byte[] bytes = L2MovableStaticMeshArchive.Write(new List<L2MovableStaticMeshRecord> { Sample(0f, 0f, 0f) });
        System.BitConverter.GetBytes(3).CopyTo(bytes, 4);
        Assert.False(L2MovableStaticMeshArchive.TryRead(bytes, out var parsed));
        Assert.Contains("unsupported version", parsed.Error);
    }

    [Fact]
    public void Shipped_lobby_archive_is_v2_and_carries_vine_PrePivot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref", "world")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        string path = Path.Combine(dir.FullName, "l2-unity", "Assets", "Resources", "Data", "Maps", "l2_lobby", "l2_lobby_MovableStaticMesh.bytes");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(2, System.BitConverter.ToInt32(bytes, 4));
        Assert.True(L2MovableStaticMeshArchive.TryRead(bytes, out var parsed), parsed.Error);
        var vines = parsed.Records.Where(r => r.MeshRef.Contains("Primitive_INDeco_Long003", System.StringComparison.Ordinal)).ToList();
        Assert.Equal(8, vines.Count);
        Assert.All(vines, v => Assert.Equal(3000f, v.PrePivotUu.z));
    }
}
