using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class L2TwoSidedFaceAuditEditModeTests
{
    static string DataRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    [Test]
    public void Original_TwoSided_clears_backface_cull()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var mat = new Material(shader) { name = "GL_CA_king10_sh" };
        mat.SetFloat("_Cull", 2f);
        L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: true, "test");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
        Assert.IsTrue(mat.doubleSidedGI);
        Object.DestroyImmediate(mat);
    }

    [Test]
    public void Missing_weapon_props_are_logged_and_not_guessed()
    {
        Shader shader = Shader.Find("L2/World/Ue2Chain");
        Assert.IsNotNull(shader, "L2/World/Ue2Chain shader missing");
        L2TwoSidedMaterials.EnsureLoaded();
        var mat = new Material(shader) { name = "no_such_weapon_material_f588" };
        LogAssert.Expect(LogType.Error, new Regex(
            @"no_such_weapon_material_f588 props missing.*expected no_such_weapon_material_f588\.props\.txt under Data/Textures, Data/SysTextures, or Data/StaticMeshes"));
        L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: true, "weapon attach");
        Object.DestroyImmediate(mat);
    }

    [Test]
    public void Subtract_does_not_carve_an_add_that_follows_it()
    {
        L2BspBrush wall = Wall(new Vector3(0f, 0f, 1f));
        L2BspBrush hole = Hole(new Vector3(0f, 1f, 1f));

        var wallAfterHole = new List<L2TileFaceAudit.Record>();
        L2TileFaceAudit.AuditBrushes("order", new[] { hole, wall }, wallAfterHole, twoSidedByShaderShortName: null);
        Assert.IsFalse(wallAfterHole.Exists(r => r.kind == "carved-away"),
            "a subtract does not cut an additive brush placed after it");

        var wallBeforeHole = new List<L2TileFaceAudit.Record>();
        L2TileFaceAudit.AuditBrushes("order", new[] { wall, hole }, wallBeforeHole, twoSidedByShaderShortName: null);
        Assert.IsTrue(wallBeforeHole.Exists(r => r.kind == "carved-away"));
    }

    [Test]
    public void Gludio_and_Gludin_audits_have_no_culled_two_sided_faces()
    {
        Assert.IsTrue(Directory.Exists(DataRoot), DataRoot);
        List<L2TileFaceAudit.Record> gludio = L2TileFaceAudit.AuditTile(DataRoot, "19_21");
        Assert.IsFalse(gludio.Exists(r => r.kind == "missing-mesh"),
            "19_21 static mesh ref is missing from the importer path");
        Assert.IsFalse(gludio.Exists(r => r.kind == "culled-two-sided" && r.subject == "GL_CA_king10_sh"),
            "GL_CA_king10_sh is TwoSided in castle_kent props and must not stay Cull Back");
        Assert.IsFalse(gludio.Exists(r => r.kind == "culled-two-sided" && r.subject == "GL_CA_king101_sh"),
            "peer castle_kent shader GL_CA_king101_sh shares the same StaticMeshes bake path (#2155)");
        List<L2TileFaceAudit.Record> gludioCulled = gludio.FindAll(r => r.kind == "culled-two-sided");
        Assert.AreEqual(0, gludioCulled.Count,
            "19_21 still has culled TwoSided materials: " + string.Join(", ", gludioCulled.ConvertAll(r => r.subject)));

        List<L2TileFaceAudit.Record> gludin = L2TileFaceAudit.AuditTile(DataRoot, "17_22");
        List<L2TileFaceAudit.Record> gludinCulled = gludin.FindAll(r => r.kind == "culled-two-sided");
        Assert.AreEqual(0, gludinCulled.Count,
            "17_22 still has culled TwoSided materials (e.g. GL_MainGate Gl_C_fence_m): "
            + string.Join(", ", gludinCulled.ConvertAll(r => r.subject)));
    }

    static L2BspBrush Wall(Vector3 position)
    {
        return new L2BspBrush
        {
            name = "Wall",
            csgOper = L2BspCsgCarver.CsgAdd,
            position = position,
            prePivot = Vector3.zero,
            polyFlags = new[] { "PF_Default" },
            polygons = new[]
            {
                new L2BspPoly
                {
                    texture = "castle_kent_t.GL_CA_king10_sh",
                    polyFlags = new[] { "PF_Default" },
                    origin = Vector3.zero,
                    textureU = Vector3.right,
                    textureV = Vector3.forward,
                    vertices = new[]
                    {
                        new Vector3(0f, 0f, 0f),
                        new Vector3(512f, 0f, 0f),
                        new Vector3(512f, 0f, 256f),
                        new Vector3(0f, 0f, 256f),
                    }
                }
            }
        };
    }

    static L2BspBrush Hole(Vector3 position)
    {
        // Closed axis-aligned box volume (-10,-20,-10)..(600,20,400) in world
        // space: a real CSG subtract polyhedron (6 quad faces), so the audit
        // exercises the production plane carver (BuildVolume requires >=4
        // faces; the previous single-face "hole" only made sense under the
        // old bounding-box carver and is not a valid UE2 brush).
        Vector3 min = new Vector3(-10f, -20f, -10f) - position;
        Vector3 max = new Vector3(600f, 20f, 400f) - position;
        Vector3 c000 = new Vector3(min.x, min.y, min.z);
        Vector3 c100 = new Vector3(max.x, min.y, min.z);
        Vector3 c110 = new Vector3(max.x, max.y, min.z);
        Vector3 c010 = new Vector3(min.x, max.y, min.z);
        Vector3 c001 = new Vector3(min.x, min.y, max.z);
        Vector3 c101 = new Vector3(max.x, min.y, max.z);
        Vector3 c111 = new Vector3(max.x, max.y, max.z);
        Vector3 c011 = new Vector3(min.x, max.y, max.z);
        return new L2BspBrush
        {
            name = "Hole",
            csgOper = L2BspCsgCarver.CsgSubtract,
            position = position,
            prePivot = Vector3.zero,
            polyFlags = new[] { "PF_Default" },
            polygons = new[]
            {
                Face(c000, c100, c110, c010),
                Face(c101, c111, c011, c001),
                Face(c000, c010, c011, c001),
                Face(c100, c101, c111, c110),
                Face(c000, c001, c101, c100),
                Face(c010, c110, c111, c011),
            }
        };
    }

    static L2BspPoly Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        return new L2BspPoly
        {
            texture = "Engine.DefaultTexture",
            polyFlags = new[] { "PF_Default" },
            vertices = new[] { a, b, c, d }
        };
    }
}
