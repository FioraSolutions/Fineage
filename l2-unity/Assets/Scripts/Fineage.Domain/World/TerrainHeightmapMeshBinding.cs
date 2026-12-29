using System;
using System.Collections.Generic;

public static class TerrainHeightmapMeshBinding
{
    public const int OrientationVariantCount = 8;
    public const int RetailBakeOrientation = 1;
    public static int MeshVertexIndex(int gridX, int gridZ, int vertexSide) => gridZ * vertexSide + gridX;
    public static void HeightTexelForMeshGrid(int orientation, int gridX, int gridZ, int heightmapWidth, int heightmapHeight, out int iu, out int iv)
    {
        iu = gridX; iv = gridZ;
        if ((orientation & 1) != 0) { int t = iu; iu = iv; iv = t; }
        if ((orientation & 2) != 0) iu = heightmapWidth - 1 - iu;
        if ((orientation & 4) != 0) iv = heightmapHeight - 1 - iv;
    }
    public struct OrientationScore { public int Orientation; public double MedianAbsErrM; public double MaxAbsErrM; }
    public static OrientationScore BestOrientationAgainstMeshHeights(TerrainHeightmapSamples heights, IReadOnlyList<float> meshLocalYM, int vertexSide, float locationZUu, float scaleZUu, float cornerLocalYm, float uuToUnity)
    {
        OrientationScore best = default;
        bool haveBest = false;
        foreach (OrientationScore score in ScoreAllOrientationsAgainstMeshHeights(
                     heights, meshLocalYM, vertexSide, locationZUu, scaleZUu, cornerLocalYm, uuToUnity))
        {
            if (!haveBest || score.MedianAbsErrM < best.MedianAbsErrM)
            {
                best = score;
                haveBest = true;
            }
        }
        return best;
    }

    public static OrientationScore[] ScoreAllOrientationsAgainstMeshHeights(
        TerrainHeightmapSamples heights,
        IReadOnlyList<float> meshLocalYM,
        int vertexSide,
        float locationZUu,
        float scaleZUu,
        float cornerLocalYm,
        float uuToUnity)
    {
        const int n = 256;
        var scores = new OrientationScore[OrientationVariantCount];
        for (int o = 0; o < OrientationVariantCount; o++)
        {
            var errs = new List<double>(n * n);
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    HeightTexelForMeshGrid(o, ix, iz, heights.Width, heights.Height, out int iu, out int iv);
                    double bmpLocalY = L2Ue2Terrain.HeightUu(heights.Texel(iu, iv), locationZUu, scaleZUu) * uuToUnity - cornerLocalYm;
                    errs.Add(Math.Abs(meshLocalYM[MeshVertexIndex(ix, iz, vertexSide)] - bmpLocalY));
                }
            }
            errs.Sort();
            scores[o] = new OrientationScore
            {
                Orientation = o,
                MedianAbsErrM = errs[errs.Count / 2],
                MaxAbsErrM = errs[errs.Count - 1],
            };
        }
        return scores;
    }
}
