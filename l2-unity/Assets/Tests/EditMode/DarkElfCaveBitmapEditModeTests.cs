using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Data guard for #2274 (not a red-proof test: it is green on dev by design).
/// The shipped 20_18 retail sheet (257×257 vertices, 256×256 quads) must cut out
/// exactly the quads the retail QuadVisibilityBitmap hides: 4,172 hidden quads.
/// Unity quad (x,z) is visible iff bitmap bit (bx=z, by=x) is set — the same
/// swap the terrain converter applies (<c>IsUnityQuadVisible</c>). The guard
/// re-derives the mapping from the shipped mesh YAML, so a future rebake that
/// resurrects a hole, drops a quad, or flips the axes fails here loudly.
/// The PlayMode <c>DarkElfTerrainSheet</c> test proves the runtime behaviour;
/// this guard protects the baked data itself.
/// </summary>
public sealed class DarkElfCaveBitmapEditModeTests
{
    const string Tile = "20_18";
    const int BitmapWords = 2048;
    const int RetailVertexSide = 257;
    const int RetailVertexCount = RetailVertexSide * RetailVertexSide;
    const int RetailQuadSide = 256;
    const int BitmapQuadSide = 255;
    const int ExpectedHidden = 4172;

    static string TileDir => Path.Combine(Application.dataPath, "Resources/Data/Maps", Tile);
    static string MeshPath => Path.Combine(TileDir, Tile + "_Mesh.asset");
    static string InfoPath => Path.Combine(TileDir, "Meta", "TerrainInfo0.txt");

    [Test]
    public void Sheet_mesh_cuts_out_exactly_the_bitmap_hidden_quads()
    {
        Assert.IsTrue(File.Exists(MeshPath), "missing shipped sheet mesh " + MeshPath);
        Assert.IsTrue(File.Exists(InfoPath), "missing retail dump " + InfoPath);

        int[] words = ReadBitmapWords(InfoPath);
        HashSet<int> hiddenByBitmap = HiddenBitmapQuads(words);
        Assert.AreEqual(ExpectedHidden, hiddenByBitmap.Count,
            "retail bitmap hidden-quad count changed; update the guard and the PlayMode expectations together");

        byte[] raw = File.ReadAllBytes(MeshPath);
        int vertexCount = IntField(raw, "m_VertexCount", MeshPath);
        int format = IntField(raw, "m_IndexFormat", MeshPath);
        Assert.AreEqual(RetailVertexCount, vertexCount, Tile + " sheet must stay a 257×257 retail vertex lattice");

        Vector3[] positions;
        ReadPositions(raw, vertexCount, out positions);
        uint[] indices = Indices(HexField(raw, "m_IndexBuffer", MeshPath), MeshPath, format);

        var present = DrawnRetailQuads(positions, indices, vertexCount);

        var resurrected = new List<string>();
        var droppedVisible = new List<string>();
        for (int qz = 0; qz < RetailQuadSide; qz++)
        {
            for (int qx = 0; qx < RetailQuadSide; qx++)
            {
                int id = qz * RetailQuadSide + qx;
                bool hidden = hiddenByBitmap.Contains(id);
                bool hasTriangles = present.Contains(id);
                if (hidden && hasTriangles)
                    resurrected.Add("quad (" + qx + "," + qz + ") is hidden in the bitmap but drawn in the mesh");
                else if (!hidden && !hasTriangles)
                    droppedVisible.Add("quad (" + qx + "," + qz + ") is visible in the bitmap but missing from the mesh");
            }
        }

        Assert.IsEmpty(resurrected, "bitmap-vs-mesh mismatches (resurrected holes):\n" + string.Join("\n", resurrected));
        Assert.IsEmpty(droppedVisible, "bitmap-vs-mesh mismatches (dropped quads):\n" + string.Join("\n", droppedVisible));
        Assert.AreEqual(RetailQuadSide * RetailQuadSide - ExpectedHidden, present.Count,
            "distinct drawn quads must equal visible quads");
    }

    static bool IsUnityQuadVisible(int[] words, int unityX, int unityZ)
    {
        // Same law as L2TerrainInfoParser.IsUnityQuadVisible → IsQuadVisible(words, unityZ, unityX).
        const int quadVisibilitySize = 256;
        int i = unityX * quadVisibilitySize + unityZ;
        return ((words[i / 32] >> (i % 32)) & 1) != 0;
    }

    static HashSet<int> HiddenBitmapQuads(int[] words)
    {
        var hidden = new HashSet<int>();
        for (int qz = 0; qz < BitmapQuadSide; qz++)
        {
            for (int qx = 0; qx < BitmapQuadSide; qx++)
            {
                if (!IsUnityQuadVisible(words, qx, qz))
                    hidden.Add(qz * RetailQuadSide + qx);
            }
        }
        return hidden;
    }

    static HashSet<int> DrawnRetailQuads(Vector3[] positions, uint[] indices, int vertexCount)
    {
        int[] gridX = new int[vertexCount];
        int[] gridZ = new int[vertexCount];
        DeriveGridIndices(positions, gridX, gridZ);

        var drawn = new HashSet<int>();
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int qx = int.MaxValue;
            int qz = int.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                uint v = indices[t + k];
                Assert.Less(v, (uint)vertexCount, MeshPath + ": index out of range");
                if (gridX[v] < qx) qx = gridX[v];
                if (gridZ[v] < qz) qz = gridZ[v];
            }
            drawn.Add(qz * RetailQuadSide + qx);
        }
        return drawn;
    }

    static int[] ReadBitmapWords(string path)
    {
        var words = new Dictionary<int, int>();
        foreach (string line in File.ReadAllLines(path))
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("QuadVisibilityBitmap(", StringComparison.Ordinal))
                continue;
            int close = trimmed.IndexOf(')');
            int eq = trimmed.IndexOf('=', close);
            Assert.GreaterOrEqual(close, 0, path + ": malformed QuadVisibilityBitmap line: " + line);
            Assert.GreaterOrEqual(eq, 0, path + ": malformed QuadVisibilityBitmap line: " + line);
            int index = int.Parse(trimmed.Substring("QuadVisibilityBitmap(".Length, close - "QuadVisibilityBitmap(".Length), CultureInfo.InvariantCulture);
            int word = int.Parse(trimmed.Substring(eq + 1).Trim(), CultureInfo.InvariantCulture);
            words[index] = word;
        }
        Assert.AreEqual(BitmapWords, words.Count, path + ": QuadVisibilityBitmap must have 2048 words");
        var arr = new int[BitmapWords];
        for (int i = 0; i < BitmapWords; i++)
        {
            Assert.IsTrue(words.TryGetValue(i, out arr[i]), path + ": missing bitmap word " + i);
        }
        return arr;
    }

    // ---- minimal shipped-mesh YAML reader (same laws as L2TerrainMeshGridEditModeTests) ----

    static int IndexOf(byte[] haystack, string needle, int from)
    {
        byte[] pattern = Encoding.ASCII.GetBytes(needle);
        for (int i = from; i <= haystack.Length - pattern.Length; i++)
        {
            int j = 0;
            while (j < pattern.Length && haystack[i + j] == pattern[j])
                j++;
            if (j == pattern.Length)
                return i;
        }
        return -1;
    }

    static int IntAfter(byte[] raw, int at, string path)
    {
        while (at < raw.Length && (raw[at] == (byte)' ' || raw[at] == (byte)'\t'))
            at++;
        int start = at;
        if (at < raw.Length && raw[at] == (byte)'-')
            at++;
        while (at < raw.Length && raw[at] >= (byte)'0' && raw[at] <= (byte)'9')
            at++;
        Assert.Greater(at, start, path + ": expected a number at " + start);
        return int.Parse(Encoding.ASCII.GetString(raw, start, at - start), CultureInfo.InvariantCulture);
    }

    static int IntField(byte[] raw, string field, string path)
    {
        int at = IndexOf(raw, field + ":", 0);
        Assert.GreaterOrEqual(at, 0, path + ": no " + field);
        return IntAfter(raw, at + field.Length + 1, path);
    }

    static int HexValue(byte b)
    {
        if (b >= (byte)'0' && b <= (byte)'9') return b - '0';
        if (b >= (byte)'a' && b <= (byte)'f') return b - 'a' + 10;
        if (b >= (byte)'A' && b <= (byte)'F') return b - 'A' + 10;
        return -1;
    }

    static byte[] HexField(byte[] raw, string field, string path)
    {
        int at = IndexOf(raw, field + ":", 0);
        Assert.GreaterOrEqual(at, 0, path + ": no " + field);
        at += field.Length + 1;
        while (at < raw.Length && (raw[at] == (byte)' ' || raw[at] == (byte)'\t'))
            at++;
        int start = at;
        while (at < raw.Length && HexValue(raw[at]) >= 0)
            at++;
        int digits = at - start;
        Assert.AreEqual(0, digits % 2, path + ": " + field + " has an odd hex length");
        var bytes = new byte[digits / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)((HexValue(raw[start + i * 2]) << 4) | HexValue(raw[start + i * 2 + 1]));
        return bytes;
    }

    static uint[] Indices(byte[] raw, string path, int format)
    {
        int size = format == 0 ? 2 : 4;
        int count = raw.Length / size;
        var indices = new uint[count];
        for (int i = 0; i < count; i++)
            indices[i] = size == 2 ? BitConverter.ToUInt16(raw, i * 2) : BitConverter.ToUInt32(raw, i * 4);
        return indices;
    }

    static void ReadPositions(byte[] raw, int vertexCount, out Vector3[] positions)
    {
        byte[] data = HexField(raw, "_typelessdata", MeshPath);
        int channels = IndexOf(raw, "m_Channels:", 0);
        Assert.GreaterOrEqual(channels, 0, MeshPath + ": no m_Channels");

        var offsets = new int[14];
        var dimensions = new int[14];
        int at = channels;
        for (int i = 0; i < 14; i++)
        {
            int offsetAt = IndexOf(raw, "offset:", at);
            int dimAt = IndexOf(raw, "dimension:", offsetAt);
            Assert.Greater(dimAt, offsetAt, MeshPath + ": truncated m_Channels");
            offsets[i] = IntAfter(raw, offsetAt + "offset:".Length, MeshPath);
            dimensions[i] = IntAfter(raw, dimAt + "dimension:".Length, MeshPath);
            at = dimAt + "dimension:".Length;
        }

        Assert.AreEqual(3, dimensions[0], MeshPath + ": position channel is not 3D");
        int stride = (data.Length + vertexCount - 1) / vertexCount;
        Assert.AreEqual(vertexCount * stride, data.Length, MeshPath + ": vertex stream is not a whole number of vertices");

        positions = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            int p = i * stride + offsets[0];
            positions[i] = new Vector3(
                BitConverter.ToSingle(data, p),
                BitConverter.ToSingle(data, p + 4),
                BitConverter.ToSingle(data, p + 8));
        }
    }

    static void DeriveGridIndices(Vector3[] positions, int[] gridX, int[] gridZ)
    {
        var xs = new List<float>();
        var zs = new List<float>();
        for (int i = 0; i < positions.Length; i++)
        {
            if (!xs.Contains(positions[i].x))
                xs.Add(positions[i].x);
            if (!zs.Contains(positions[i].z))
                zs.Add(positions[i].z);
        }
        xs.Sort();
        zs.Sort();
        Assert.AreEqual(RetailVertexSide, xs.Count, MeshPath + ": sheet X side must stay 257 retail vertices");
        Assert.AreEqual(RetailVertexSide, zs.Count, MeshPath + ": sheet Z side must stay 257 retail vertices");

        var xIndex = new Dictionary<float, int>();
        for (int i = 0; i < xs.Count; i++)
            xIndex[xs[i]] = i;
        var zIndex = new Dictionary<float, int>();
        for (int i = 0; i < zs.Count; i++)
            zIndex[zs[i]] = i;

        for (int i = 0; i < positions.Length; i++)
        {
            gridX[i] = xIndex[positions[i].x];
            gridZ[i] = zIndex[positions[i].z];
        }
    }
}
