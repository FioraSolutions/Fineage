using UnityEngine;

/// <summary>
/// Samples shipped retail terrain sheets in the same frame as
/// <see cref="MapTileTerrainSheetPlacement"/> and <see cref="TerrainRetailSheetHeightBuilder"/>.
/// </summary>
public static class MapTileShippedTerrainSheetSampling
{
    public const int RetailVertexSide = 257;

    public static float SampleMeshWorldY(
        Mesh terrainMesh,
        Vector3 unityCorner,
        Vector3 unityScale,
        float worldX,
        float worldZ)
    {
        if (terrainMesh == null)
        {
            Debug.LogError("[MapTileTerrain] SampleMeshWorldY: terrain mesh is null");
            return float.NaN;
        }

        Vector3[] verts = terrainMesh.vertices;
        if (verts == null || verts.Length != RetailVertexSide * RetailVertexSide)
        {
            Debug.LogError("[MapTileTerrain] SampleMeshWorldY: expected " + (RetailVertexSide * RetailVertexSide)
                + " vertices, got " + (verts?.Length ?? 0));
            return float.NaN;
        }

        if (unityScale.x <= 0f || unityScale.z <= 0f)
        {
            Debug.LogError("[MapTileTerrain] SampleMeshWorldY: invalid terrain scale " + unityScale);
            return float.NaN;
        }

        float lx = (worldX - unityCorner.x) / unityScale.x;
        float lz = (worldZ - unityCorner.z) / unityScale.z;
        float gx = lx * (RetailVertexSide - 1);
        float gz = lz * (RetailVertexSide - 1);
        if (gx < 0f || gz < 0f || gx > RetailVertexSide - 1 || gz > RetailVertexSide - 1)
        {
            Debug.LogError("[MapTileTerrain] SampleMeshWorldY: world point (" + worldX + "," + worldZ
                + ") is outside the unit sheet grid");
            return float.NaN;
        }

        int x0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, RetailVertexSide - 2);
        int z0 = Mathf.Clamp(Mathf.FloorToInt(gz), 0, RetailVertexSide - 2);
        float fx = gx - x0;
        float fz = gz - z0;

        float LocalY(int ix, int iz) => verts[iz * RetailVertexSide + ix].y;
        float y00 = LocalY(x0, z0);
        float y10 = LocalY(x0 + 1, z0);
        float y01 = LocalY(x0, z0 + 1);
        float y11 = LocalY(x0 + 1, z0 + 1);
        float localY = (1f - fx) * (1f - fz) * y00
            + fx * (1f - fz) * y10
            + (1f - fx) * fz * y01
            + fx * fz * y11;
        return unityCorner.y + localY * unityScale.y;
    }

    public static bool TrySampleHeightmapWorldYUu(
        TerrainHeightmapSamples heights,
        Vector3 locationUu,
        Vector3 terrainScaleUu,
        float xUu,
        float yUu,
        out float heightUu)
    {
        heightUu = 0f;
        if (heights == null)
        {
            Debug.LogError("[MapTileTerrain] TrySampleHeightmapWorldYUu: heightmap samples missing");
            return false;
        }

        ushort[] fileSamples = heights.CopyFileOrderSamples();
        return L2Ue2Terrain.TryHeightAt(
            fileSamples,
            heights.Width,
            heights.Height,
            locationUu,
            terrainScaleUu,
            xUu,
            yUu,
            out heightUu,
            out _,
            out _,
            out _);
    }
}