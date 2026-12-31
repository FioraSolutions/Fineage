#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Height-field normals for the retail 257×257 sheet. Uses neighbour-derived border heights
/// (already in <paramref name="localHeights"/>) so shared edges get a continuous normal field.
/// </summary>
public static class TerrainRetailSheetNormalBuilder
{
    public static void ApplyNormals(Mesh mesh, TerrainRetailVertexGrid grid, float[] localHeights)
    {
        if (mesh == null)
            throw new System.ArgumentNullException(nameof(mesh));
        if (localHeights == null || localHeights.Length != grid.VertexCount)
        {
            throw new System.InvalidOperationException(
                "[TerrainRetail] normal build: height count " + (localHeights?.Length ?? 0)
                + " != vertex count " + grid.VertexCount);
        }

        float stepX = 1f / grid.QuadsX;
        float stepZ = 1f / grid.QuadsY;
        int w = grid.VertexWidth;
        int h = grid.VertexHeight;
        var normals = new Vector3[localHeights.Length];

        for (int vz = 0; vz < h; vz++)
        {
            for (int vx = 0; vx < w; vx++)
            {
                int ix0 = vx > 0 ? vx - 1 : vx;
                int ix1 = vx < w - 1 ? vx + 1 : vx;
                int iz0 = vz > 0 ? vz - 1 : vz;
                int iz1 = vz < h - 1 ? vz + 1 : vz;

                float hL = localHeights[grid.VertexIndex(ix0, vz)];
                float hR = localHeights[grid.VertexIndex(ix1, vz)];
                float hD = localHeights[grid.VertexIndex(vx, iz0)];
                float hU = localHeights[grid.VertexIndex(vx, iz1)];

                float dxSpan = (ix1 - ix0) * stepX;
                float dzSpan = (iz1 - iz0) * stepZ;
                var tangentX = new Vector3(dxSpan, hR - hL, 0f);
                var tangentZ = new Vector3(0f, hU - hD, dzSpan);
                Vector3 n = Vector3.Cross(tangentZ, tangentX);
                if (n.sqrMagnitude < 1e-14f)
                    n = Vector3.up;
                else
                    n.Normalize();
                normals[grid.VertexIndex(vx, vz)] = n;
            }
        }

        mesh.normals = normals;
        mesh.RecalculateTangents();
    }
}
#endif