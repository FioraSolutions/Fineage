using System.Linq;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class L2MovableStaticMeshClassifierTests
{
    const string LobbyTile = "l2_lobby";
    const string LobbyPackage = "Lobby";

    static string RepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null)
        {
            if (System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref", "world")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new System.InvalidOperationException("repository root not found from " + System.AppContext.BaseDirectory);
    }

    [Fact]
    public void Classifier_treats_MovableStaticMeshActor_as_reconstructed()
    {
        Assert.True(L2WorldExportClassifier.IsReconstructedClass("MovableStaticMeshActor"));
    }

    [Fact]
    public void FindInputGaps_requires_bytes_even_when_actor_is_in_t3d()
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(LobbyTile, root);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
        L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, LobbyTile);

        Assert.Contains("MovableStaticMeshActor0", inputs.ActorNames);

        inputs.MovableStaticMeshArchiveActorNames.Remove("MovableStaticMeshActor0");
        inputs.MovableStaticMeshArchiveReadError = null;

        L2WorldBakeClassificationResult result = L2WorldExportClassifier.Classify(package, inputs);
        L2WorldBakeInputGap gap = result.InputGaps.Single(g => g.Name == "MovableStaticMeshActor0");

        Assert.Contains("l2_lobby_MovableStaticMesh.bytes has no row for MovableStaticMeshActor0", gap.Reason);
    }

    [Fact]
    public void FindInputGaps_surfaces_unreadable_bytes_archive()
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(LobbyTile, root);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
        L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, LobbyTile);

        inputs.MovableStaticMeshArchiveActorNames.Clear();
        inputs.MovableStaticMeshArchiveReadError = "truncated L2MS payload";

        L2WorldBakeClassificationResult result = L2WorldExportClassifier.Classify(package, inputs);
        Assert.All(
            result.InputGaps.Where(g => g.ObjectClass == "MovableStaticMeshActor"),
            g => Assert.Contains("l2_lobby_MovableStaticMesh.bytes is unreadable (truncated L2MS payload)", g.Reason));
    }
}