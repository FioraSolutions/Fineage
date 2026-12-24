using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PR A3 (#2788): t3d static-mesh bake must never ingest <c>MovableStaticMeshActor</c> rows
/// (those spawn only from <c>_MovableStaticMesh.bytes</c> at runtime).
/// </summary>
public sealed class L2T3dMovableStaticMeshBakeEditModeTests
{
    const string LobbyTile = "l2_lobby";
    const int LobbyStaticMeshActorBlocks = 1343;

    [Test]
    public void T3d_parser_does_not_place_movable_static_mesh_actors()
    {
        string t3d = StaticMeshUtils.GetT3DPath(LobbyTile);
        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3d);
        Assert.IsNotNull(info);
        Assert.IsNotNull(info.staticMeshes);

        int movableInT3d = CountMovableStaticMeshActorHeaders(t3d);
        Assert.AreEqual(9, movableInT3d, "lobby t3d should list nine movable actors for classifier input gaps only");

        Assert.AreEqual(
            LobbyStaticMeshActorBlocks,
            info.staticMeshes.Count,
            "lobby static-mesh bake count must stay unchanged (movable actors are not ingested from t3d)");

        foreach (L2StaticMesh mesh in info.staticMeshes)
        {
            Assert.IsFalse(
                mesh.actorName.StartsWith("MovableStaticMeshActor", System.StringComparison.Ordinal),
                "bake importer must skip " + mesh.actorName);
        }
    }

    static int CountMovableStaticMeshActorHeaders(string t3dPath)
    {
        if (string.IsNullOrEmpty(t3dPath) || !System.IO.File.Exists(t3dPath))
            return 0;

        string header = string.Concat(
            "Begin Actor Class=",
            "Movable",
            "StaticMesh",
            "Actor Name=");
        int count = 0;
        foreach (string raw in System.IO.File.ReadLines(t3dPath))
        {
            if (raw.TrimStart().StartsWith(header, System.StringComparison.Ordinal))
                count++;
        }

        return count;
    }
}