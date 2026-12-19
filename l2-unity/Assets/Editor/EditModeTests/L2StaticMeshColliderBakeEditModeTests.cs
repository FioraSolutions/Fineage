using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2502: solid-subset collider bake must decode only the Position attribute of the
/// interleaved vertex stream and honour SubMeshDescriptor.baseVertex.
/// </summary>
public sealed class L2StaticMeshColliderBakeEditModeTests
{
    const string SolidColliderRoot = "Assets/Resources/Data/Meta/StaticMeshSolidColliders";

    static Material MakeMaterial(string shaderName, string name)
    {
        Shader shader = Shader.Find(shaderName);
        Assert.IsNotNull(shader, "shader not found: " + shaderName);
        return new Material(shader) { name = name };
    }

    static Mesh MakeInterleavedMesh()
    {
        var verts = new Vector3[12];
        var normals = new Vector3[12];
        var tangents = new Vector4[12];
        var uvs = new Vector2[12];
        for (int i = 0; i < 12; i++)
        {
            verts[i] = new Vector3(100f + i * 7f, 200f + (i % 3) * 5f, -300f - (i % 4) * 3f);
            normals[i] = Vector3.up;
            tangents[i] = new Vector4(1f, 0f, 0f, 1f);
            uvs[i] = new Vector2(i * 0.1f, 1f - i * 0.05f);
        }
        var mesh = new Mesh { name = "interleaved_2502" };
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        // index buffer: [solid 0..3][foliage 4..7][solid with baseVertex 8 -> local 0..3]
        int[] indices = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 0, 1, 2, 0, 2, 3 };
        mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
        mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
        mesh.subMeshCount = 3;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, 6));
        mesh.SetSubMesh(1, new SubMeshDescriptor(6, 6));
        mesh.SetSubMesh(2, new SubMeshDescriptor(12, 6) { baseVertex = 8 });
        mesh.RecalculateBounds();
        return mesh;
    }

    [Test]
    public void Solid_subset_uses_positions_only_and_honours_base_vertex()
    {
        Mesh render = MakeInterleavedMesh();
        Assert.Greater(render.GetVertexBufferStride(0), 12, "test mesh must be interleaved");
        Material solid = MakeMaterial("Sprites/Default", "solid_2502");
        Material leaf = MakeMaterial(L2Ue2MaterialApply.TreeLeafShaderName, "leaf_2502");
        Assert.IsTrue(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(solid));
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(leaf));

        var result = L2StaticMeshColliderBake.ResolveColliderMesh(render, new[] { solid, leaf, solid }, "test_2502");
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.SolidSubset, result.Kind);
        Mesh collider = result.Mesh;
        Assert.IsNotNull(collider);

        CollectionAssert.AreEqual(render.vertices, collider.vertices);
        int[] tris = collider.triangles;
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3, 8, 9, 10, 8, 10, 11 }, tris);
        Bounds rb = render.bounds;
        rb.Expand(0.001f);
        foreach (int t in tris)
            Assert.IsTrue(rb.Contains(collider.vertices[t]), "collider vertex outside render bounds: " + collider.vertices[t]);

        Object.DestroyImmediate(collider);
        Object.DestroyImmediate(render);
        Object.DestroyImmediate(solid);
        Object.DestroyImmediate(leaf);
    }

    [Test]
    public void Every_baked_solid_collider_matches_its_render_mesh_bounds()
    {
        string abs = Path.Combine(Path.GetDirectoryName(Application.dataPath), SolidColliderRoot);
        Assert.IsTrue(Directory.Exists(abs), abs);
        string[] files = Directory.GetFiles(abs, "*_solid.asset");
        Assert.Greater(files.Length, 0, "no baked solid colliders");
        int bad = 0;
        var report = new System.Text.StringBuilder();
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            string assetPath = SolidColliderRoot + "/" + name;
            Mesh collider = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            Assert.IsNotNull(collider, assetPath);
            string renderGuid = name.Substring(0, name.Length - "_solid.asset".Length);
            string renderPath = AssetDatabase.GUIDToAssetPath(renderGuid);
            Assert.IsFalse(string.IsNullOrEmpty(renderPath), "render mesh guid not found for " + assetPath);
            Mesh render = AssetDatabase.LoadAssetAtPath<Mesh>(renderPath);
            Assert.IsNotNull(render, "render mesh missing at " + renderPath + " for " + assetPath);

            Vector3[] cv = collider.vertices;
            string reason = null;
            if (cv.Length != render.vertexCount)
                reason = "vertexCount " + cv.Length + " != render " + render.vertexCount;
            else
            {
                Bounds rb = render.bounds;
                rb.Expand(Mathf.Max(0.01f, rb.size.magnitude * 1e-4f));
                foreach (Vector3 v in cv)
                {
                    if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)
                        || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
                    { reason = "non-finite vertex"; break; }
                    if (!rb.Contains(v)) { reason = "vertex " + v + " outside render bounds " + render.bounds; break; }
                }
            }
            if (reason != null)
            {
                bad++;
                if (bad <= 20)
                    report.AppendLine(assetPath + " (" + render.name + "): " + reason);
            }
        }
        Assert.AreEqual(0, bad, bad + "/" + files.Length + " broken solid colliders:\n" + report);
    }
}
