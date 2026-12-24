using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>
/// The M2 contract: Lobby is a world input, not a login fork, and every export of every committed
/// dump gets exactly one verdict. These run without Unity, on the same <c>Fineage.Domain/World</c>
/// source the editor bake calls.
/// </summary>
public sealed class LobbyWorldExportClassificationTests
{
    const string LobbyTile = "l2_lobby";
    const string LobbyPackage = "Lobby";

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref", "world")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
    }

    static L2WorldBakeClassificationResult ClassifyLobby()
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(LobbyTile, root);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
        L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, LobbyTile);
        return L2WorldExportClassifier.Classify(package, inputs);
    }

    static L2WorldExportClassification Find(L2WorldBakeClassificationResult result, string name) =>
        result.Records.Single(r => string.Equals(r.Name, name, Ordinal));

    const StringComparison Ordinal = StringComparison.Ordinal;

    [Fact]
    public void Lobby_is_resolved_from_the_env_package_not_a_login_branch()
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(LobbyTile, root);

        Assert.Equal(LobbyPackage, tile.Package);
        Assert.True(tile.IsEnvPackage);
        Assert.EndsWith(Path.Combine("world", "env", "Lobby.unr.json.gz"), tile.DumpPath);
    }

    [Fact]
    public void Every_export_of_lobby_gets_exactly_one_verdict()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();

        Assert.Equal(3544, result.Records.Count);
        Assert.Empty(result.InputGaps);
        Assert.Equal(
            result.Records.Count,
            result.Count(L2WorldExportResolution.Reconstructed)
            + result.Count(L2WorldExportResolution.IntentionallyUnsupported)
            + result.Count(L2WorldExportResolution.NotInMap)
            + result.Count(L2WorldExportResolution.InvalidSource));

        Assert.Equal(result.Records.Count, result.Records.Select(r => r.ExportIndex).Distinct().Count());
        foreach (L2WorldExportClassification record in result.Records)
        {
            Assert.Equal(LobbyPackage, record.Package);
            Assert.False(string.IsNullOrWhiteSpace(record.ObjectClass), "export " + record.ExportIndex + " has no class");
            Assert.False(string.IsNullOrWhiteSpace(record.Reason), "export " + record.ExportIndex + " has no reason");
        }
    }

    [Fact]
    public void MovableStaticMeshActor0_is_reconstructed_and_present_in_tile_t3d()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();
        L2WorldExportClassification vine = Find(result, "MovableStaticMeshActor0");

        Assert.Equal(L2WorldExportResolution.Reconstructed, vine.Resolution);
        Assert.Equal("MovableStaticMeshActor", vine.ObjectClass);
        Assert.Equal("Primitive_FieldOBJ_S.Landmark_s.Primitive_InDecotree002", vine.Reference);

        string t3d = File.ReadAllText(L2MetaDumpResolver.Resolve(RepoRoot(), LobbyTile).T3dPath);
        Assert.Contains("Begin Actor Class=MovableStaticMeshActor Name=MovableStaticMeshActor0", t3d);
        Assert.Contains("Primitive_InDecotree002", t3d);
    }

    [Fact]
    public void StaticMeshActor73_lobby_back_is_reconstructed_with_its_mesh_reference()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();
        L2WorldExportClassification lobbyBack = Find(result, "StaticMeshActor73");

        Assert.Equal(L2WorldExportResolution.Reconstructed, lobbyBack.Resolution);
        Assert.Equal("L2_Lobby.lobby_back", lobbyBack.Reference);
        Assert.Equal("StaticMeshActor", lobbyBack.ObjectClass);

        // Reconstructed means the tile t3d carries it: the bake parses that file, not a warning.
        L2MetaDump dump = L2MetaDumpResolver.Resolve(RepoRoot(), LobbyTile);
        Assert.Equal(L2MetaDumpSource.T3d, dump.DumpSource);
        string t3d = File.ReadAllText(dump.T3dPath);
        Assert.Contains("Begin Actor Class=StaticMeshActor Name=StaticMeshActor73", t3d);
        Assert.Contains("StaticMesh=StaticMesh'L2_Lobby.lobby_back'", t3d);
    }

    [Fact]
    public void TerrainInfo0_reads_the_m1_g16_heightmap_not_a_second_source()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();
        L2WorldTerrainProvenance terrain = result.Terrain;

        Assert.NotNull(terrain);
        Assert.Equal(3, terrain.ExportIndex);
        Assert.Equal("TerrainInfo0", terrain.TerrainInfoExport);
        Assert.Equal("Lobby_terrain_t.Height", terrain.TerrainMapReference);
        Assert.Equal("import", terrain.TerrainMapKind);
        Assert.Equal(-346, terrain.TerrainMapIndex);
        Assert.Equal("Assets/Resources/Data/Textures/Lobby_terrain_t/Height.Height.bmp", terrain.HeightBmpPath);
        Assert.Equal(64f, terrain.ScaleX, 0.001f);
        Assert.Equal(64f, terrain.ScaleY, 0.001f);
        Assert.Equal(128f, terrain.ScaleZ, 0.001f);
        Assert.Equal(256, terrain.Sectors);

        Assert.Equal(L2WorldExportResolution.Reconstructed, Find(result, "TerrainInfo0").Resolution);

        // The bake input agrees: the same TerrainMap, so the pipeline and the classifier cannot differ.
        string info = File.ReadAllText(Path.Combine(
            RepoRoot(), "l2-unity", "Assets", "Resources", "Data", "Maps", LobbyTile, "Meta", "TerrainInfo0.txt"));
        Assert.Contains("TerrainMap=Texture'Lobby_terrain_t.Height'", info);

        // M1 committed that sheet from the level-owned G16; the manifest row is the proof.
        string manifest = File.ReadAllText(Path.Combine(
            RepoRoot(), "l2-unity", "docs", "interlude-ref", "world", "height-sources.tsv"));
        Assert.Contains("Assets/Resources/Data/Textures/lobby_terrain_t/Height.Height.bmp\tLobby_terrain_t.Height", manifest);
        Assert.Contains("331969d025a88d70370c5984ecb04d9ea1e337e5c0fecf8555ecb2e56948a7b3", manifest);
    }

    [Fact]
    public void Deferred_classes_are_listed_with_a_reason_not_dropped()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();

        // The M2 out-of-scope set: still present in the package, deliberately not baked.
        string[] deferred =
        {
            "Emitter", "SpriteEmitter", "BeamEmitter", "Light",
            "ZoneInfo", "SkyZoneInfo", "NMovableSunLight", "SceneManager", "ActionWarp",
            "ActionMoveCamera", "StaticMeshInstance", "TerrainSector",
        };

        foreach (string objectClass in deferred)
        {
            L2WorldExportClassification[] ofClass = result.Records
                .Where(r => string.Equals(r.ObjectClass, objectClass, Ordinal))
                .ToArray();

            Assert.NotEmpty(ofClass);
            Assert.All(ofClass, r => Assert.False(string.IsNullOrWhiteSpace(r.Reason)));
            // A deferred class may also contain editor-deleted instances; those are NotInMap, which
            // is itself a verdict, not a drop.
            Assert.Contains(ofClass, r => r.Resolution == L2WorldExportResolution.IntentionallyUnsupported);
            Assert.All(ofClass, r => Assert.True(
                r.Resolution == L2WorldExportResolution.IntentionallyUnsupported
                || r.Resolution == L2WorldExportResolution.NotInMap,
                r.Name + " is " + r.Resolution + " but " + objectClass + " is not baked in M2"));
        }

        // And a deferred export says what carries it instead, so the reason is actionable.
        Assert.Contains("OfficialWorldEmitterPlayback", Find(result, "Emitter5").Reason);
        Assert.Contains("LoginVista.json", Find(result, "ZoneInfo0").Reason);
        Assert.Contains("LoginVista.json", Find(result, "NMovableSunLight0").Reason);
    }

    [Fact]
    public void Broken_live_data_is_invalid_but_absent_and_deleted_objects_are_not()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();

        // Editor-deleted: valid UE2 state, so it is reported but never counted as broken.
        L2WorldExportClassification deleted = Find(result, "StaticMeshActor487");
        Assert.Equal(L2WorldExportResolution.NotInMap, deleted.Resolution);
        Assert.Equal("bDeleteMe", deleted.Property);
        Assert.Equal(LobbyPackage, deleted.Package);
        Assert.Equal(3518, deleted.ExportIndex);
        Assert.Contains("deleted from the map", deleted.Reason);

        // AmbientSoundObject with no AmbientSound: the class default None, so it places no sound.
        L2WorldExportClassification noSound = Find(result, "AmbientSoundObject73");
        Assert.Equal(L2WorldExportResolution.NotInMap, noSound.Resolution);
        Assert.Equal("AmbientSound", noSound.Property);

        // Brush with no CsgOper: CSG_Active, i.e. a volume UE2 never builds into the BSP.
        L2WorldExportClassification activeBrush = Find(result, "Brush18");
        Assert.Equal(L2WorldExportResolution.NotInMap, activeBrush.Resolution);
        Assert.Equal("CsgOper", activeBrush.Property);

        // Its model payload follows the owner: not a second defect.
        Assert.Equal(L2WorldExportResolution.NotInMap, Find(result, "Model19").Resolution);

        Assert.DoesNotContain(result.Records, r => r.Resolution == L2WorldExportResolution.InvalidSource);
        Assert.True(result.Succeeded, result.FailureReason());
    }

    [Fact]
    public void Every_not_in_map_record_carries_a_property_and_a_reason()
    {
        L2WorldBakeClassificationResult result = ClassifyLobby();
        L2WorldExportClassification[] notInMap = result.Records
            .Where(r => r.Resolution == L2WorldExportResolution.NotInMap)
            .ToArray();

        Assert.Equal(35, notInMap.Length);
        Assert.All(notInMap, r => Assert.False(string.IsNullOrWhiteSpace(r.Package)));
        Assert.All(notInMap, r => Assert.False(string.IsNullOrWhiteSpace(r.ObjectClass)));
        Assert.All(notInMap, r => Assert.False(string.IsNullOrWhiteSpace(r.Property)));
        Assert.All(notInMap, r => Assert.False(string.IsNullOrWhiteSpace(r.Reason)));
    }

    [Fact]
    public void Lobby_input_gap_rules_hold_for_every_committed_tile()
    {
        string root = RepoRoot();
        string maps = Path.Combine(root, "l2-unity", "Assets", "Resources", "Data", "Maps");

        foreach (string dir in Directory.GetDirectories(maps).OrderBy(x => x, StringComparer.Ordinal))
        {
            string tileId = Path.GetFileName(dir);
            if (tileId == "Meta")
                continue;

            L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(tileId, root);
            L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
            L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, tileId);

            L2WorldBakeClassificationResult result = L2WorldExportClassifier.Classify(package, inputs);

            // A tile with no classify input cannot succeed by checking nothing.
            if (!result.BakeInputPresent)
            {
                Assert.False(result.Succeeded, tileId + " has no Meta t3d and must not report success");
                Assert.NotEmpty(result.InputGaps);
            }

            // Every gap is about live output, and never about a deferred or not-in-map export.
            string rootNorm = root.Replace('\\', '/').TrimEnd('/');
            foreach (L2WorldBakeInputGap gap in result.InputGaps)
            {
                Assert.Equal(L2WorldExportResolution.Reconstructed, gap.Resolution);
                Assert.False(string.IsNullOrWhiteSpace(gap.Reason));
                Assert.DoesNotContain(rootNorm, gap.Reason.Replace('\\', '/'));
                L2WorldExportClassification record = result.Records.Single(r => r.ExportIndex == gap.ExportIndex);
                Assert.Equal(L2WorldExportResolution.Reconstructed, record.Resolution);
            }
        }
    }

    [Fact]
    public void Committed_lobby_report_matches_the_current_classification()
    {
        string path = L2WorldExportReport.ReportPath(RepoRoot(), LobbyPackage);
        L2WorldBakeClassificationResult result = ClassifyLobby();

        // Regenerate: dotnet run --project tools/world-export-report -- --write --tile l2_lobby
        Assert.Equal(L2WorldExportReport.Render(result, result.Terrain), L2WorldExportReport.ReadAllText(path));

        L2WorldExportReportFile committed = L2WorldExportReport.Load(path);
        Assert.Equal(LobbyPackage, committed.Package);
        Assert.Equal(3544, committed.Records.Count);
        Assert.True(committed.BakeInputPresent);
        Assert.Empty(committed.InputGaps);
        Assert.Equal(3, committed.Terrain.ExportIndex);
        Assert.Equal("Lobby_terrain_t.Height", committed.Terrain.TerrainMapReference);
        Assert.Equal(L2WorldExportResolution.Reconstructed, committed.Find("StaticMeshActor73").Resolution);
    }

    [Fact]
    public void Classifier_table_covers_every_class_in_every_committed_dump()
    {
        string world = Path.Combine(RepoRoot(), "l2-unity", "docs", "interlude-ref", "world");
        var known = new HashSet<string>(L2WorldExportClassifier.KnownClasses, StringComparer.Ordinal);
        var missing = new SortedSet<string>(StringComparer.Ordinal);

        foreach (string dump in Directory.GetFiles(Path.Combine(world, "maps"), "*.unr.json*")
                     .Concat(Directory.GetFiles(Path.Combine(world, "env"), "*.unr.json*")))
        {
            L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(dump);
            foreach (L2InterludeWorldExport export in package.Exports)
            {
                if (!known.Contains(export.Class))
                    missing.Add(export.Class);
            }
        }

        Assert.True(missing.Count == 0,
            "no bake policy for class(es) " + string.Join(", ", missing)
            + ": add them to L2WorldExportClassifier instead of dropping the export");
    }
}
