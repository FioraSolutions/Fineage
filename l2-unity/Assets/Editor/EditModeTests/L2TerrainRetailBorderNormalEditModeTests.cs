using NUnit.Framework;
using UnityEngine;

public sealed class L2TerrainRetailBorderNormalEditModeTests
{
    [Test]
    public void Border_column_normal_uses_neighbour_height_in_stencil()
    {
        var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(8, 8));
        int q = grid.QuadsX;
        float[] heights = BuildRampHeights(grid);
        Vector3[] normals = ComputeNormals(grid, heights);

        Vector3 beforeBorder = normals[grid.VertexIndex(q - 1, q / 2)];
        Vector3 onBorder = normals[grid.VertexIndex(q, q / 2)];
        Assert.That(Vector3.Distance(beforeBorder, onBorder), Is.LessThan(1e-3f));
    }


    static float[] BuildRampHeights(TerrainRetailVertexGrid grid, int xOffset = 0)
    {
        var heights = new float[grid.VertexCount];
        for (int vz = 0; vz < grid.VertexHeight; vz++)
        {
            for (int vx = 0; vx < grid.VertexWidth; vx++)
                heights[grid.VertexIndex(vx, vz)] = (xOffset + vx) * 0.04f + vz * 0.011f;
        }
        return heights;
    }

    static Vector3[] ComputeNormals(TerrainRetailVertexGrid grid, float[] heights)
    {
        var mesh = new Mesh();
        int w = grid.VertexWidth;
        int h = grid.VertexHeight;
        var verts = new Vector3[w * h];
        float stepX = 1f / grid.QuadsX;
        float stepZ = 1f / grid.QuadsY;
        int i = 0;
        for (int z = 0; z < h; z++)
        {
            for (int x = 0; x < w; x++)
            {
                verts[i] = new Vector3(x * stepX, heights[i], z * stepZ);
                i++;
            }
        }
        mesh.vertices = verts;
        TerrainRetailSheetNormalBuilder.ApplyNormals(mesh, grid, heights);
        return mesh.normals;
    }
}