using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2375 rebake: partial <c>DrawScale3D=(X=-1)</c> must not collapse Y/Z to 0 on church / courtyard meshes.
/// </summary>
public sealed class TalkingIsland17_25MirroredStaticMeshEditModeTests
{
    const string Tile = "17_25";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    [Test]
    public void DrawScale3D_with_only_X_sets_missing_axes_to_one()
    {
        Vector3 scale = L2MetaDataUtils.ParseDrawScale3D("    DrawScale3D=(X=-1.000000)");
        Assert.AreEqual(-1f, scale.x, 0.0001f);
        Assert.AreEqual(1f, scale.y, 0.0001f);
        Assert.AreEqual(1f, scale.z, 0.0001f);
    }

    [Test]
    public void T3d_StaticMeshActor6_carries_mirror_on_X_only()
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, Tile);
        L2MetaDumpResolver.RequireT3dPath(placementDump);
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(Tile);
        L2StaticMesh actor6 = null;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            if (dump.staticMeshes[i].actorName == "StaticMeshActor6")
            {
                actor6 = dump.staticMeshes[i];
                break;
            }
        }

        Assert.IsNotNull(actor6, "StaticMeshActor6 (SI_CH_Body) missing from t3d parse");
        Assert.IsTrue(actor6.hasDrawScale3D);
        Assert.AreEqual(-1f, actor6.drawScale3D.x, 0.0001f);
        Assert.AreEqual(1f, actor6.drawScale3D.y, 0.0001f);
        Assert.AreEqual(1f, actor6.drawScale3D.z, 0.0001f);
    }

    [Test]
    public void Baked_prefab_has_no_degenerate_mirror_scales_on_church_meshes()
    {
        string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(Tile);
        string yaml = File.ReadAllText(prefabPath);

        Assert.IsFalse(
            yaml.Contains("m_LocalScale: {x: -1, y: 0, z: 0}"),
            "committed 17_25 StaticMeshes.prefab still has DrawScale3D=(X=-1) degenerate scale");

        MatchCollection mirrors = Regex.Matches(
            yaml,
            @"m_LocalScale: \{x: -1(?:\.0+)?, y: 1(?:\.0+)?, z: 1(?:\.0+)?\}");
        Assert.GreaterOrEqual(
            mirrors.Count,
            19,
            "expected all 19 X-mirrored static meshes in 17_25 StaticMeshes.prefab to carry unit Y/Z scale");
    }
}
