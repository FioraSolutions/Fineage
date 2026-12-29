#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class TerrainToMesh : MonoBehaviour
{
    /// <summary>
    /// One quad is two triangles over grid cells (x,z)-(x+1,z)-(x,z+1)-(x+1,z+1).
    /// A quad is skipped only when the official bitmap hides it.
    /// </summary>
    private void SetTriangles(Mesh mesh, TerrainRetailVertexGrid spec) {
        int width = spec.VertexWidth;
        var triangles = new List<int>(spec.QuadsX * spec.QuadsY * 6);
        for (int z = 0; z < spec.QuadsY; z++) {
            for (int x = 0; x < spec.QuadsX; x++) {
                if (applyQuadVisibilityHoles && !MeshQuadVisible(x, z, spec))
                    continue;
                int a = z * width + x;
                int b = a + 1;
                int c = a + width;
                int d = c + 1;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }
        mesh.SetTriangles(triangles, 0);
    }

    private void SetTriangles(Mesh mesh, TerrainGridSpec spec) {
        int width = spec.Width;
        var triangles = new List<int>(spec.QuadsX * spec.QuadsY * 6);
        for (int z = 0; z < spec.QuadsY; z++) {
            for (int x = 0; x < spec.QuadsX; x++) {
                if (applyQuadVisibilityHoles && !MeshQuadVisible(x, z, spec))
                    continue;
                int a = z * width + x;
                int b = a + 1;
                int c = a + width;
                int d = c + 1;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }
        mesh.SetTriangles(triangles, 0);
    }

    /// <summary>
    /// Official bitmap is a fixed 256x256-bit plane whose valid quads are 0..254 on both
    /// axes (bit 255 is padding). A mesh quad is hidden when any official cell it covers is
    /// hidden, so a coarser sheet cannot resurrect a hole.
    /// </summary>
    private bool MeshQuadVisible(int x, int z, TerrainRetailVertexGrid spec) {
        return MeshQuadVisibleCore(x, z, spec.QuadsX, spec.QuadsY);
    }

    private bool MeshQuadVisible(int x, int z, TerrainGridSpec spec) {
        return MeshQuadVisibleCore(x, z, spec.QuadsX, spec.QuadsY);
    }

    private bool MeshQuadVisibleCore(int x, int z, int quadsX, int quadsY) {
        int[] words = quadVisibilityBitmap;
        if (words == null) {
            return true;
        }

        int maskQuads = L2TerrainInfoParser.QuadVisibilityQuadSide;
        if (quadsX == maskQuads && quadsY == maskQuads) {
            return L2TerrainInfoParser.IsUnityQuadVisible(words, x, z);
        }
        if (quadsX == maskQuads + 1 && quadsY == maskQuads + 1) {
            if (x >= maskQuads || z >= maskQuads) return true;
            return L2TerrainInfoParser.IsUnityQuadVisible(words, x, z);
        }

        int x0 = x * maskQuads / quadsX;
        int x1 = (x + 1) * maskQuads / quadsX;
        int z0 = z * maskQuads / quadsY;
        int z1 = (z + 1) * maskQuads / quadsY;
        for (int zz = z0; zz < z1; zz++) {
            for (int xx = x0; xx < x1; xx++) {
                if (!L2TerrainInfoParser.IsUnityQuadVisible(words, xx, zz)) {
                    return false;
                }
            }
        }

        return true;
    }

    private void SetUVs(Mesh mesh, TerrainGridSpec spec) {
        Vector2[] uvs = new Vector2[spec.VertexCount];
        int i = 0;
        for (int z = 0; z < spec.Height; z++) {
            for (int x = 0; x < spec.Width; x++) {
                uvs[i] = spec.MeshUv(x, z);
                i++;
            }
        }
        mesh.uv = uvs;
    }

    public void ApplyRetailHeights() {
        if (!useRetailVertexGrid || retailLocalHeights == null)
            throw new InvalidOperationException("[Interlude terrain] retail grid heights were not built");

        var mf = dest.GetComponent<MeshFilter>();
        Mesh mesh = mf.sharedMesh;
        if (mesh == null)
            throw new InvalidOperationException("[Interlude terrain] BuildMeshBase did not create a source mesh");

        Vector3[] verts = mesh.vertices;
        if (verts.Length != retailLocalHeights.Length)
        {
            throw new InvalidOperationException(
                "[Interlude terrain] retail height count " + retailLocalHeights.Length
                + " != vertex count " + verts.Length);
        }

        for (int i = 0; i < verts.Length; i++)
            verts[i].y = retailLocalHeights[i];
        mesh.vertices = verts;
        TerrainRetailSheetNormalBuilder.ApplyNormals(mesh, retailGrid, retailLocalHeights);
        mesh.RecalculateBounds();
    }

    public void ConvertTerrain(bool optimize) {
        Vector3 terrainSize = terrain.terrainData.size;
        if (!(terrainSize.x > 0f && terrainSize.y > 0f && terrainSize.z > 0f)) {
            throw new System.InvalidOperationException(
                "[Interlude terrain] terrain '" + terrain.name + "' has size " + terrainSize +
                "; SampleHeight would return NaN. Check heightmap dimensions and TerrainScale.");
        }

        // get the bounds of the terrain
        var bounds = terrain.terrainData.bounds;

        var mf = dest.GetComponent<MeshFilter>();
        Mesh mesh = mf.sharedMesh;
        if (mesh == null)
            throw new System.InvalidOperationException("[Interlude terrain] BuildMeshBase did not create a source mesh");

        List<Vector3> newVerts = new List<Vector3>();
        foreach(var vert in mesh.vertices) {
            var wPos = dest.transform.localToWorldMatrix * vert;
            var newVert = vert;
            // Terrain.SampleHeight takes a world-space XZ position in Unity 6.
            // At this stage both the source terrain and destination sit at the
            // same temporary origin, so wPos is the correct sample position.
            newVert.y = terrain.SampleHeight(wPos);
            if (float.IsNaN(newVert.y) || float.IsInfinity(newVert.y)) {
                throw new System.InvalidOperationException(
                    "[Interlude terrain] terrain '" + terrain.name + "' sampled height " + newVert.y + " at " + wPos + ".");
            }
            newVerts.Add(newVert);
        }
        mesh.SetVertices(newVerts.ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        if (optimize) {
            mesh.Optimize();
        }
    }
}
#endif
