using System.Collections.Generic;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2447: BSP brush render windings — PF_TwoSided and material cull, colliders unchanged.</summary>
public sealed class L2BrushBuilderTwoSided2447EditModeTests
{
    readonly List<Object> _cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = _cleanup.Count - 1; i >= 0; i--)
        {
            if (_cleanup[i] != null)
                Object.DestroyImmediate(_cleanup[i]);
        }
        _cleanup.Clear();
    }

    /// <summary>Synthetic brush materials use the same cull path as production binds.</summary>
    Material MakeLitMaterial(bool shaderTwoSided)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader, "URP Lit shader missing");
        var mat = new Material(shader) { name = "brush_test_mat" };
        Assert.IsTrue(L2TwoSidedMaterials.Apply(mat, shaderTwoSided, mat.name),
            "URP Lit must accept _Cull via L2TwoSidedMaterials.Apply");
        _cleanup.Add(mat);
        return mat;
    }

    static void EmitQuad(
        string[] polyFlags,
        Vector3 authoredNormal,
        Vector3[] localVerts,
        Material mat,
        bool solidCollider,
        out List<Vector3> verts,
        out List<Vector3> norms,
        out List<int> renderTris,
        out List<int> colliderVerts,
        out int colliderSpanStart)
    {
        var world = new Vector3[localVerts.Length];
        for (int i = 0; i < localVerts.Length; i++)
            world[i] = VectorUtils.ConvertPosToUnity(localVerts[i]);

        var poly = new L2BspPoly
        {
            polyFlags = polyFlags,
            normal = authoredNormal,
            origin = Vector3.zero,
            textureU = Vector3.right * 128f,
            textureV = Vector3.forward * 128f,
            texture = "castle_kent_t.GL_CA_king10_sh",
        };

        verts = new List<Vector3>();
        norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        renderTris = new List<int>();
        colliderVerts = new List<int>();

        L2BrushBspFaceEmitter.EmitWorldFace(
            localVerts,
            world,
            poly,
            mat,
            256f,
            256f,
            solidCollider,
            verts,
            norms,
            uvs,
            renderTris,
            colliderVerts,
            out colliderSpanStart);
    }

    static Vector3[] DefaultQuadVerts() => new[]
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(512f, 0f, 0f),
        new Vector3(512f, 0f, 256f),
        new Vector3(0f, 0f, 256f),
    };

    [Test]
    public void One_sided_cull_back_emits_single_render_winding_matching_face_normal()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        Vector3[] local = DefaultQuadVerts();
        Vector3 authored = Vector3.forward;
        EmitQuad(new[] { "PF_Default" }, authored, local, mat, solidCollider: false,
            out List<Vector3> verts, out List<Vector3> norms, out List<int> tris,
            out List<int> collider, out _);

        Assert.AreEqual(4, verts.Count, "one-sided render should emit one quad fan (4 verts on current dev: still 4, not 8)");
        Assert.AreEqual(6, tris.Count, "two triangles for one quad");
        Vector3 faceN = L2BrushBspWindingPolicy.ResolveFaceNormal(verts.ToArray(), authored);
        Assert.Greater(Vector3.Dot(norms[0], faceN), 0.99f);
        Assert.Greater(Vector3.Dot(norms[0], authored.normalized), 0.99f);
        Assert.AreEqual(0, collider.Count);
    }

    [Test]
    public void Props_two_sided_texture_with_cull_back_emits_two_windings()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        EmitQuad(new[] { "PF_Default" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out List<Vector3> verts, out List<Vector3> norms, out List<int> tris,
            out _, out _);
        Assert.AreEqual(8, verts.Count, "props TwoSided (GL_CA_king10_sh) must add a back fan when material culls");
        Assert.AreEqual(12, tris.Count);
        Assert.AreEqual(-1f, Vector3.Dot(norms[0], norms[4]), 0.01f);
    }

    [Test]
    public void Props_two_sided_texture_with_cull_off_keeps_single_fan()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: true);
        EmitQuad(new[] { "PF_Default" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out List<Vector3> verts, out _, out List<int> tris, out _, out _);
        Assert.AreEqual(4, verts.Count);
        Assert.AreEqual(6, tris.Count);
    }

    [Test]
    public void Pf_two_sided_with_cull_back_emits_two_windings_with_reversed_back_normals()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        EmitQuad(new[] { "PF_TwoSided" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out List<Vector3> verts, out List<Vector3> norms, out List<int> tris,
            out _, out int colliderStart);

        Assert.AreEqual(8, verts.Count);
        Assert.AreEqual(12, tris.Count);
        Assert.AreEqual(-1f, Vector3.Dot(norms[0], norms[4]), 0.01f);
        Assert.AreEqual(0, colliderStart);
    }

    [Test]
    public void Two_sided_shader_material_cull_off_emits_single_render_winding()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: true);
        EmitQuad(new[] { "PF_Default" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out _, out _, out List<int> tris, out _, out _);
        Assert.AreEqual(6, tris.Count, "Cull Off materials must not double-draw with a second fan");
    }

    [Test]
    public void Original_two_sided_shader_props_material_uses_cull_off_single_fan()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(shader);
        var mat = new Material(shader) { name = "GL_CA_king10_sh" };
        _cleanup.Add(mat);
        L2TwoSidedMaterials.BindSharedMaterial(mat, logIfPropsMissing: true, "2447-test");
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
        EmitQuad(new[] { "PF_Default" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out List<Vector3> verts, out _, out List<int> tris, out _, out _);
        Assert.AreEqual(4, verts.Count);
        Assert.AreEqual(6, tris.Count);
    }

    [Test]
    public void Pf_two_sided_plus_cull_off_material_still_single_render_winding()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: true);
        EmitQuad(new[] { "PF_TwoSided" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out List<Vector3> verts, out _, out List<int> tris, out _, out _);
        Assert.AreEqual(4, verts.Count);
        Assert.AreEqual(6, tris.Count);
    }

    [Test]
    public void Mirrored_vertex_order_aligns_front_winding_to_authored_normal()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        // Wound for +Z geometric normal but authored normal points -Z (mirrored brush case).
        Vector3[] local =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 256f),
            new Vector3(512f, 0f, 256f),
            new Vector3(512f, 0f, 0f),
        };
        Vector3 authored = Vector3.back;
        EmitQuad(new[] { "PF_Default" }, authored, local, mat, solidCollider: false,
            out List<Vector3> verts, out List<Vector3> norms, out _, out _, out _);
        Vector3 resolved = L2BrushBspWindingPolicy.ResolveFaceNormal(verts.ToArray(), authored);
        Assert.Greater(Vector3.Dot(resolved, authored), 0.99f);
        Assert.Greater(Vector3.Dot(norms[0], authored), 0.99f);
    }

    [Test]
    public void Solid_one_sided_face_keeps_dual_collider_vertices()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        EmitQuad(new[] { "PF_Default" }, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: true,
            out List<Vector3> verts, out _, out List<int> tris, out List<int> collider, out int colliderStart);

        Assert.AreEqual(6, tris.Count, "render stays single-sided");
        Assert.AreEqual(8, verts.Count, "collider back copy still emitted");
        Assert.AreEqual(0, colliderStart);
        Assert.AreEqual(8, collider.Count);
        Assert.AreEqual(0, collider[0]);
        Assert.AreEqual(7, collider[7]);
    }

    [Test]
    public void Null_or_empty_poly_flags_treated_as_one_sided_without_error()
    {
        Material mat = MakeLitMaterial(shaderTwoSided: false);
        EmitQuad(null, Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out _, out _, out List<int> trisNull, out _, out _);
        EmitQuad(new string[0], Vector3.forward, DefaultQuadVerts(), mat, solidCollider: false,
            out _, out _, out List<int> trisEmpty, out _, out _);
        Assert.AreEqual(6, trisNull.Count);
        Assert.AreEqual(6, trisEmpty.Count);
    }

    [Test]
    public void Resolve_face_normal_flips_when_geometry_opposes_authored_normal()
    {
        var world = new[]
        {
            Vector3.zero,
            new Vector3(0f, 0f, 1f),
            new Vector3(1f, 0f, 1f),
        };
        Vector3 n = L2BrushBspWindingPolicy.ResolveFaceNormal(world, Vector3.back);
        Assert.Greater(Vector3.Dot(n, Vector3.back), 0.99f);
    }
}