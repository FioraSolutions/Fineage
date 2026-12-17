#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2337: changing <see cref="Mesh.indexFormat"/> via the combined triangles accessor collapses
/// submeshes; <see cref="MeshSaverEditor.SaveMeshToPath"/> must preserve per-submesh indices.
/// </summary>
public sealed class MeshSaverEditorEditModeTests
{
    const int LargeVertexCount = 0x10001;

    [Test]
    public void SaveMeshToPath_preserves_submeshes_when_promoting_index_format()
    {
        var mesh = new Mesh { name = "MeshSaver_submesh_test" };
        var verts = new Vector3[LargeVertexCount];
        for (int i = 0; i < verts.Length; i++)
            verts[i] = new Vector3(i, 0f, 0f);
        mesh.vertices = verts;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
        mesh.SetTriangles(new[] { 3, 4, 5 }, 1);

        int[] sub0Before = mesh.GetTriangles(0);
        int[] sub1Before = mesh.GetTriangles(1);
        Assert.AreEqual(IndexFormat.UInt16, mesh.indexFormat);
        Assert.AreEqual(2, mesh.subMeshCount);

        string relPath = "Assets/Tests/EditMode/_MeshSaver_submesh_test.asset";
        string absPath = Path.Combine(Application.dataPath, "..", relPath);
        try
        {
            if (File.Exists(absPath))
                AssetDatabase.DeleteAsset(relPath);

            Mesh saved = MeshSaverEditor.SaveMeshToPath(mesh, relPath, makeNewInstance: true, optimizeMesh: false);
            Assert.AreEqual(IndexFormat.UInt32, saved.indexFormat);
            Assert.AreEqual(2, saved.subMeshCount);
            CollectionAssert.AreEqual(sub0Before, saved.GetTriangles(0));
            CollectionAssert.AreEqual(sub1Before, saved.GetTriangles(1));
        }
        finally
        {
            if (File.Exists(absPath))
                AssetDatabase.DeleteAsset(relPath);
        }
    }
}
#endif