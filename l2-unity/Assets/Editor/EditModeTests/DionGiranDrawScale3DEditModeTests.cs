using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Regression tests for the 10 Dion/Giran tiles whose Meta t3d files were generated
/// before <c>DrawScale3D</c> export was added (causing mirrored meshes such as
/// <c>20_22</c> <c>StaticMeshActor33</c> <c>Dion_NV_Wall02</c> to bake unmirrored).
/// </summary>
public sealed class DionGiranDrawScale3DEditModeTests
{
    static readonly (string Tile, int ExpectedT3dDrawScale3D, int ExpectedPrefabNegScales)[] DionGiranTiles =
    {
        ("20_22", 44, 35),
        ("21_21", 57, 56),
        ("21_22", 18, 11),
        ("21_23", 83, 81),
        ("22_21", 18, 17),
        ("22_22", 21, 0),
        ("22_23", 10, 10),
        ("23_21", 43, 25),
        ("23_22", 48, 43),
        ("23_23", 52, 43),
    };

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    [Test]
    public void Dion_20_22_StaticMeshActor33_wall_carries_X_mirror_in_t3d()
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, "20_22");
        L2MetaDumpResolver.RequireT3dPath(placementDump);
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor("20_22");

        L2StaticMesh wall = null;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            if (dump.staticMeshes[i].actorName == "StaticMeshActor33")
            {
                wall = dump.staticMeshes[i];
                break;
            }
        }

        Assert.IsNotNull(wall, "StaticMeshActor33 (Dion_NV_Wall02) missing from 20_22.t3d parse");
        Assert.AreEqual("Dion_NorthVillage_S.Dion_NV_Wall02", wall.staticMesh);
        Assert.IsTrue(wall.hasDrawScale3D, "StaticMeshActor33 must carry DrawScale3D");
        Assert.AreEqual(-1f, wall.drawScale3D.x, 0.0001f);
        Assert.AreEqual(1f, wall.drawScale3D.y, 0.0001f);
        Assert.AreEqual(1f, wall.drawScale3D.z, 0.0001f);
    }

    [Test]
    public void Dion_20_22_StaticMeshActor33_wall_is_mirrored_in_prefab()
    {
        string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath("20_22");
        string yaml = File.ReadAllText(prefabPath);

        Match goMatch = Regex.Match(
            yaml,
            @"--- !u!1 &\d+\r?\nGameObject:\r?\n(?:(?!--- !u!).)*?component: \{fileID: (\d+)\}(?:(?!--- !u!).)*?m_Name: StaticMeshActor33\r?\n",
            RegexOptions.Singleline);
        Assert.IsTrue(goMatch.Success, "StaticMeshActor33 GameObject not found in 20_22 StaticMeshes.prefab");

        string transformId = goMatch.Groups[1].Value;
        Match trMatch = Regex.Match(
            yaml,
            $@"--- !u!4 &{transformId}\r?\nTransform:\r?\n(?:(?!--- !u!).)*?m_LocalScale: \{{x: (-?\d+(?:\.\d+)?), y: (-?\d+(?:\.\d+)?), z: (-?\d+(?:\.\d+)?)\}}",
            RegexOptions.Singleline);
        Assert.IsTrue(trMatch.Success, $"Transform {transformId} for StaticMeshActor33 not found");

        float sx = float.Parse(trMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        float sy = float.Parse(trMatch.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        float sz = float.Parse(trMatch.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(-1f, sx, 0.001f, "Dion_NV_Wall02 (StaticMeshActor33) must be X-mirrored");
        Assert.AreEqual(1f, sy, 0.001f);
        Assert.AreEqual(1f, sz, 0.001f);
    }

    [Test]
    public void All_10_Dion_Giran_tiles_carry_restored_DrawScale3D_in_t3d_and_prefabs()
    {
        foreach (var (tile, expectedT3d, expectedPrefabNeg) in DionGiranTiles)
        {
            L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(tile);
            int actualT3d = 0;
            for (int i = 0; i < dump.staticMeshes.Count; i++)
            {
                if (dump.staticMeshes[i].hasDrawScale3D)
                    actualT3d++;
            }

            Assert.AreEqual(
                expectedT3d,
                actualT3d,
                $"{tile}.t3d should carry all {expectedT3d} restored DrawScale3D entries");

            string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tile);
            string yaml = File.ReadAllText(prefabPath);

            Assert.IsFalse(
                yaml.Contains("m_LocalScale: {x: -1, y: 0, z: 0}"),
                $"{tile} StaticMeshes.prefab contains degenerate scale");

            if (expectedPrefabNeg > 0)
            {
                MatchCollection negScales = Regex.Matches(yaml, @"m_LocalScale: \{[^}]*-[^}]*\}");
                Assert.GreaterOrEqual(
                    negScales.Count,
                    expectedPrefabNeg,
                    $"{tile} StaticMeshes.prefab should contain at least {expectedPrefabNeg} mirrored m_LocalScale entries");
            }
        }
    }
}
