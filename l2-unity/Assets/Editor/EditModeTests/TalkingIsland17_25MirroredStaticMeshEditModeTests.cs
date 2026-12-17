using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2375 rebake: partial <c>DrawScale3D=(X=-1)</c> must not collapse Y/Z to 0 on church / courtyard meshes.
/// </summary>
public sealed class TalkingIsland17_25MirroredStaticMeshEditModeTests
{
    const string Tile = "17_25";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    static readonly string[] MirroredChurchMeshRefs =
    {
        "SI_V_S.SI_CH_Body",
        "interior_B_ch_s.SI_CH_Inner",
        "speakingfighter_s.SI_Fighter_wall",
    };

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
        foreach (string meshRef in MirroredChurchMeshRefs)
        {
            string pattern = "meshRef: \"?" + Regex.Escape(meshRef) + "\"?[\\s\\S]{0,800}?m_LocalScale: \\{x: ([^,]+), y: ([^,]+), z: ([^}]+)\\}";
            Match m = Regex.Match(yaml, pattern);
            Assert.IsTrue(m.Success, "no prefab placement for meshRef " + meshRef);
            float x = float.Parse(m.Groups[1].Value);
            float y = float.Parse(m.Groups[2].Value);
            float z = float.Parse(m.Groups[3].Value);
            Assert.Greater(Mathf.Abs(y), 0.5f, meshRef + " degenerate localScale.y");
            Assert.Greater(Mathf.Abs(z), 0.5f, meshRef + " degenerate localScale.z");
            if (x < 0f)
            {
                Assert.AreEqual(1f, y, 0.01f, meshRef + " mirror must keep |y|");
                Assert.AreEqual(1f, z, 0.01f, meshRef + " mirror must keep |z|");
            }
        }

        Assert.IsFalse(
            yaml.Contains("m_LocalScale: {x: -1, y: 0, z: 0}"),
            "committed 17_25 StaticMeshes.prefab still has DrawScale3D=(X=-1) degenerate scale");
    }
}