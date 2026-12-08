using System;
using System.IO;
using Xunit;

/// <summary>
/// The one Meta placement dump rule (#2064). The t3d is a tile's only placement dump; a tile
/// that still carries the retired <c>Meta/StaticMeshActor.json</c> sidecar fails the resolver,
/// naming the tile, both paths and the actor diff, instead of one dump silently winning.
/// </summary>
public sealed class L2MetaDumpResolverTests : IDisposable
{
    readonly string root;

    public L2MetaDumpResolverTests()
    {
        root = Path.Combine(Path.GetTempPath(), "fineage-meta-dump-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    public void Dispose()
    {
        try { Directory.Delete(root, true); } catch (IOException) { }
    }

    string MetaFolder(string tile)
    {
        string meta = Path.Combine(root, "l2-unity", "Assets", "Resources", "Data", "Maps", tile, "Meta");
        Directory.CreateDirectory(meta);
        return meta;
    }

    static string ActorBlock(string name, string mesh, float x, float y, float z, int yaw)
    {
        return "    Begin Actor Class=StaticMeshActor Name=" + name + "\n"
            + "        StaticMesh=StaticMesh'" + mesh + "'\n"
            + "        Location=(X=" + x.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
            + ",Y=" + y.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
            + ",Z=" + z.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ")\n"
            + "        Rotation=(Yaw=" + yaw + ")\n"
            + "        DrawScale=1.000000\n"
            + "    End Actor\n";
    }

    static string T3d(params string[] blocks)
    {
        return "Begin Map Name=Test\n" + string.Concat(blocks) + "End Map\n";
    }

    static string Sidecar(params (string name, string mesh, float x, float y, float z, int yaw)[] actors)
    {
        var text = new System.Text.StringBuilder();
        text.Append("{\"x\":0,\"y\":0,\"z\":0,\"staticMeshes\":[");
        for (int i = 0; i < actors.Length; i++)
        {
            if (i > 0) text.Append(',');
            var a = actors[i];
            text.Append("{\"name\":\"").Append(a.name)
                .Append("\",\"staticMesh\":\"").Append(a.mesh)
                .Append("\",\"x\":").Append(a.x.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"y\":").Append(a.y.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"z\":").Append(a.z.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Append(",\"yaw\":").Append(a.yaw).Append('}');
        }
        text.Append("]}");
        return text.ToString();
    }

    [Fact]
    public void Tile_with_only_a_t3d_resolves_to_that_dump()
    {
        string meta = MetaFolder("17_25");
        File.WriteAllText(Path.Combine(meta, "17_25.t3d"),
            T3d(ActorBlock("StaticMeshActor1", "speaking1F_S.Cylinder01", 1f, 2f, 3f, 0)));

        L2MetaDump dump = L2MetaDumpResolver.ResolveFromMetaFolder(meta, "17_25");

        Assert.Equal(L2MetaDumpSource.T3d, dump.DumpSource);
        Assert.Equal(Path.Combine(meta, "17_25.t3d"), dump.DumpPath);
        Assert.True(dump.HasActors);
        Assert.Single(dump.Actors);
        Assert.Equal("speaking1f_s.cylinder01", dump.Actors[0].Mesh);
    }

    [Fact]
    public void Tile_without_any_dump_places_nothing()
    {
        L2MetaDump dump = L2MetaDumpResolver.ResolveFromMetaFolder(MetaFolder("17_24"), "17_24");

        Assert.Equal(L2MetaDumpSource.None, dump.DumpSource);
        Assert.Null(dump.DumpPath);
        Assert.False(dump.HasActors);
        Assert.Empty(dump.Actors);
    }

    [Fact]
    public void A_lingering_sidecar_fails_and_names_the_tile_and_both_paths()
    {
        string meta = MetaFolder("17_25");
        string t3d = Path.Combine(meta, "17_25.t3d");
        string json = Path.Combine(meta, "StaticMeshActor.json");
        File.WriteAllText(t3d,
            T3d(ActorBlock("StaticMeshActor1", "speaking1F_S.Cylinder01", 1f, 2f, 3f, 0)));
        // The sidecar also carries the three editor-deleted actors the t3d never had.
        File.WriteAllText(json, Sidecar(
            ("StaticMeshActor1", "speaking1F_S.Cylinder01", 1f, 2f, 3f, 0),
            ("StaticMeshActor574", "FX_E_S.Flameset.Default_Flame01", 10f, 20f, 30f, 0),
            ("StaticMeshActor586", "FX_E_S.Flameset.Default_Flame01", 11f, 21f, 31f, 0),
            ("StaticMeshActor627", "FX_E_S.Flameset.Default_Flame01", 12f, 22f, 32f, 0)));

        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => L2MetaDumpResolver.ResolveFromMetaFolder(meta, "17_25"));

        Assert.Contains("17_25", error.Message);
        Assert.Contains(t3d, error.Message);
        Assert.Contains(json, error.Message);
        Assert.Contains("right-only StaticMeshActor574", error.Message);
        Assert.Contains("right-only StaticMeshActor586", error.Message);
        Assert.Contains("right-only StaticMeshActor627", error.Message);
        Assert.Contains("delete the json", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_sidecar_without_a_t3d_still_fails()
    {
        string meta = MetaFolder("16_24");
        File.WriteAllText(Path.Combine(meta, "StaticMeshActor.json"),
            Sidecar(("StaticMeshActor1", "giran_village_s.giran_platform01", 0f, 0f, 0f, 0)));

        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => L2MetaDumpResolver.ResolveFromMetaFolder(meta, "16_24"));

        Assert.Contains("16_24", error.Message);
        Assert.Contains("the sidecar has 1 actor(s) but the tile has no t3d", error.Message);
    }

    [Fact]
    public void Same_placement_is_mesh_position_and_yaw_only()
    {
        var a = new L2MetaDumpActor { Mesh = "speaking1f_s.cylinder01", X = 1f, Y = 2f, Z = 3f, Yaw = 100 };
        var b = new L2MetaDumpActor { Mesh = "SPEAKING1F_S.Cylinder01", X = 1.2f, Y = 2f, Z = 3f, Yaw = 65536 + 101 };

        Assert.True(L2MetaDumpResolver.SamePlacement(a, b));

        b.Mesh = "fx_e_s.flameset.default_flame01";
        Assert.False(L2MetaDumpResolver.SamePlacement(a, b));
    }

    [Fact]
    public void Actor_diff_is_null_when_both_sides_agree()
    {
        var left = new[] { new L2MetaDumpActor { Mesh = "a.b", X = 0f, Y = 0f, Z = 0f, Yaw = 0 } };
        var right = new[] { new L2MetaDumpActor { Mesh = "a.b", X = 0f, Y = 0f, Z = 0f, Yaw = 0 } };

        Assert.Null(L2MetaDumpResolver.DescribeActorDiff(left, right));
        Assert.NotNull(L2MetaDumpResolver.DescribeActorDiff(left, Array.Empty<L2MetaDumpActor>()));
    }

    [Fact]
    public void The_committed_tiles_all_resolve_to_the_t3d()
    {
        // The repo has one placement dump per tile: no committed sidecar may come back.
        string repoRoot = LobbyRepoRoot();
        foreach (string tile in new[] { "17_25", "16_24", "16_25", "l2_lobby" })
        {
            L2MetaDump dump = L2MetaDumpResolver.Resolve(repoRoot, tile);
            Assert.Equal(L2MetaDumpSource.T3d, dump.DumpSource);
            Assert.False(File.Exists(dump.SidecarPath(L2MetaDumpResolver.LegacyJsonName)),
                tile + " still carries the retired StaticMeshActor.json");
        }
    }

    static string LobbyRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "l2-unity", "Assets", "Resources", "Data", "Maps")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
    }
}
