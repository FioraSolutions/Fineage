#if (UNITY_EDITOR) 
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGenerator
{
    private void GenerateHeightmaps(TerrainData terrainData, L2TerrainInfo terrainInfo, TerrainGridSpec grid) {
        byte[] terrainMap = File.ReadAllBytes(terrainInfo.terrainMapPath);

        // Unity's heightmap vertex count is 2^n+1. The extra vertex repeats the
        // last texel so the sheet is not moved by a sector. Vertex i sits on
        // texel i of L2Ue2Terrain (file row 0 is the +Y edge).
        int verts = grid.Width + 1;
        terrainData.heightmapResolution = verts;
        float[,] heights = new float[verts, verts];

        using (BinaryReader reader = new BinaryReader(new MemoryStream(terrainMap))) {
            reader.ReadBytes(54);

            for (int fileRow = 0; fileRow < grid.Height; fileRow++)
                for (int j = 0; j < grid.Width; j++)
                    heights[j, grid.Height - 1 - fileRow] = reader.ReadUInt16() / (float)ushort.MaxValue;
        }

        for (int i = 0; i < verts; i++) {
            heights[i, grid.Height] = heights[i, grid.Height - 1];
            heights[grid.Width, i] = heights[grid.Width - 1, i];
        }

        terrainData.SetHeights(0, 0, heights);

    }
}
#endif
