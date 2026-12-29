using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Terrain sheet meshes are baked from a 256x256-bit QuadVisibilityBitmap and a 256x256
/// heightmap. A 257x257 bake (subdivisions = 256) addresses vertex 65,536, which a 16-bit
/// index buffer cannot represent: Unity wraps it and the shipped mesh draws needles across
/// the tile — the default <c>m_IndexFormat: 0</c> with 65,536 vertices and index 65,535
/// present is exactly that state.
///
/// These checks read the shipped mesh assets straight from YAML, so they run without opening
/// a scene and catch a bad bake before it ships. The law under test is
/// <see cref="TerrainGridSpec"/>: one heightmap pixel is one vertex, quads are W-1 by H-1,
/// and the index format follows the vertex count.
/// </summary>
public class L2TerrainMeshGridEditModeTests
{
    static readonly string MapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");

    /// <summary>
    /// Shipped terrain sheet meshes: the tile's own <c>&lt;tile&gt;_Mesh</c>, its <c>Safenet_Mesh</c>
    /// and <c>l2_lobby_Mesh</c>. A bare <c>_Mesh</c> suffix is not enough: <c>Brushes_Mesh</c> and
    /// <c>SkyBackdrop_Mesh</c> also end in <c>_Mesh</c> but are not terrain sheets (brush geometry
    /// and the sky dome), so the index-format and triangle-grid laws do not apply to them.
    /// </summary>
    static List<string> SheetMeshes()
    {
        Assert.IsTrue(Directory.Exists(MapRoot), "no tile root at " + MapRoot);
        var meshes = new List<string>();
        foreach (string path in Directory.GetFiles(MapRoot, "*.asset", SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            string dir = Path.GetFileName(Path.GetDirectoryName(path));
            if (!(name == dir + "_Mesh" || name == "Safenet_Mesh" || name == "l2_lobby_Mesh"))
                continue;
            meshes.Add(path);
        }
        meshes.Sort(StringComparer.Ordinal);
        Assert.IsNotEmpty(meshes, "no terrain sheet meshes under " + MapRoot);
        return meshes;
    }

    static List<string> TileMeshes()
    {
        return SheetMeshes();
    }

    // ---- raw YAML mesh reader -------------------------------------------------

    static int IndexOf(byte[] haystack, string needle, int from)
    {
        var pattern = Encoding.ASCII.GetBytes(needle);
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

    static int IntField(byte[] raw, string field, string path)
    {
        int at = IndexOf(raw, field + ":", 0);
        Assert.GreaterOrEqual(at, 0, path + ": no " + field);
        at += field.Length + 1;
        while (at < raw.Length && (raw[at] == (byte)' ' || raw[at] == (byte)'\t'))
            at++;
        int start = at;
        while (at < raw.Length && raw[at] >= (byte)'0' && raw[at] <= (byte)'9')
            at++;
        Assert.Greater(at, start, path + ": " + field + " is not a number");
        return int.Parse(Encoding.ASCII.GetString(raw, start, at - start), CultureInfo.InvariantCulture);
    }

    static int HexValue(byte b)
    {
        if (b >= (byte)'0' && b <= (byte)'9') return b - '0';
        if (b >= (byte)'a' && b <= (byte)'f') return b - 'a' + 10;
        if (b >= (byte)'A' && b <= (byte)'F') return b - 'A' + 10;
        return -1;
    }

    /// <summary>Decode the hex run that follows <paramref name="field"/> on the same line.</summary>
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

    /// <summary>
    /// Unity serializes 14 vertex channels in a fixed order (position, normal, tangent, color,
    /// texcoord0..7, blend weight, blend index). <c>Mesh.Optimize</c> drops the ones a mesh does
    /// not use, so the stride varies: a terrain mesh is 48 bytes (position/normal/color/uv0), a
    /// safenet mesh is 20 (position/uv0 only). Read the stream by the declared offsets.
    /// </summary>
    static void ReadVertexStream(byte[] raw, string path, int vertexCount,
        out Vector3[] positions, out Vector3[] normals, out bool hasNormals)
    {
        byte[] data = HexField(raw, "_typelessdata", path);
        int channels = IndexOf(raw, "m_Channels:", 0);
        Assert.GreaterOrEqual(channels, 0, path + ": no m_Channels");

        var offsets = new int[14];
        var dimensions = new int[14];
        int at = channels;
        for (int i = 0; i < 14; i++)
        {
            int offsetAt = IndexOf(raw, "offset:", at);
            int dimAt = IndexOf(raw, "dimension:", offsetAt);
            Assert.Greater(dimAt, offsetAt, path + ": truncated m_Channels");
            offsets[i] = IntAfter(raw, offsetAt + "offset:".Length, path);
            dimensions[i] = IntAfter(raw, dimAt + "dimension:".Length, path);
            at = dimAt + "dimension:".Length;
        }

        Assert.AreEqual(3, dimensions[0], path + ": position channel is not 3D");
        hasNormals = dimensions[1] == 3;
        int maxEnd = offsets[0] + 12;
        if (hasNormals)
            maxEnd = Mathf.Max(maxEnd, offsets[1] + 12);
        if (dimensions[4] == 2)
            maxEnd = Mathf.Max(maxEnd, offsets[4] + 8);
        int stride = (data.Length + vertexCount - 1) / vertexCount;
        Assert.GreaterOrEqual(stride, maxEnd, path + ": vertex stride " + stride + " is shorter than its channels");
        Assert.AreEqual(vertexCount * stride, data.Length, path + ": vertex stream is not a whole number of vertices");

        positions = new Vector3[vertexCount];
        normals = hasNormals ? new Vector3[vertexCount] : null;
        for (int i = 0; i < vertexCount; i++)
        {
            int o = i * stride;
            int p = o + offsets[0];
            positions[i] = new Vector3(
                BitConverter.ToSingle(data, p), BitConverter.ToSingle(data, p + 4), BitConverter.ToSingle(data, p + 8));
            if (hasNormals)
            {
                int n = o + offsets[1];
                normals[i] = new Vector3(
                    BitConverter.ToSingle(data, n), BitConverter.ToSingle(data, n + 4), BitConverter.ToSingle(data, n + 8));
            }
        }
    }

    static int IntAfter(byte[] raw, int at, string path)
    {
        while (at < raw.Length && (raw[at] == (byte)' ' || raw[at] == (byte)'\t'))
            at++;
        int start = at;
        while (at < raw.Length && raw[at] >= (byte)'0' && raw[at] <= (byte)'9')
            at++;
        Assert.Greater(at, start, path + ": expected a number at " + start);
        return int.Parse(Encoding.ASCII.GetString(raw, start, at - start), CultureInfo.InvariantCulture);
    }

    static byte[] ReadAsset(string path)
    {
        return File.ReadAllBytes(path);
    }

    // ---- tests ---------------------------------------------------------------

    [Test]
    public void Every_tile_mesh_has_a_readable_heightmap_grid()
    {
        var failures = new List<string>();
        int checkedTiles = 0;
        foreach (string mesh in TileMeshes())
        {
            string tile = Path.GetFileName(Path.GetDirectoryName(mesh));
            string info = Path.Combine(MapRoot, tile, "Meta", "TerrainInfo0.txt");
            if (!File.Exists(info))
            {
                failures.Add(tile + ": no TerrainInfo0.txt for " + Path.GetFileName(mesh));
                continue;
            }

            try
            {
                var grid = TerrainGridSpec.ReadHeightmap(TerrainMapAssetPath(info), tile);
                byte[] rawMesh = ReadAsset(mesh);
                int vertexCount = IntField(rawMesh, "m_VertexCount", mesh);
                int retailVerts = (grid.Width + 1) * (grid.Height + 1);
                if (vertexCount == retailVerts)
                {
                    var retail = TerrainRetailVertexGrid.FromHeightmap(grid);
                    Assert.AreEqual(256, retail.QuadsX, tile + ": retail grid quads");
                    Assert.AreEqual(retailVerts, vertexCount, tile);
                }
                else
                {
                    Assert.AreEqual(grid.Width * grid.Height, grid.VertexCount, tile);
                    Assert.AreEqual(grid.Width - 1, grid.QuadsX, tile);
                    Assert.AreEqual(grid.Height - 1, grid.QuadsY, tile);
                }
                checkedTiles++;
            }
            catch (Exception error)
            {
                failures.Add(error.Message);
            }
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
        Assert.GreaterOrEqual(checkedTiles, 40, "expected the full shipped tile set");
    }

    [Test]
    public void Index_format_matches_vertex_count()
    {
        var failures = new List<string>();
        foreach (string mesh in SheetMeshes())
        {
            byte[] raw = ReadAsset(mesh);
            int vertexCount = IntField(raw, "m_VertexCount", mesh);
            int format = IntField(raw, "m_IndexFormat", mesh);
            var expected = vertexCount <= 0xFFFF ? IndexFormat.UInt16 : IndexFormat.UInt32;
            int expectedValue = expected == IndexFormat.UInt16 ? 0 : 1;
            if (format != expectedValue)
            {
                failures.Add(Path.GetFileName(mesh) + ": " + vertexCount + " vertices but m_IndexFormat "
                    + format + ", expected " + expectedValue + " (" + expected + ")");
            }
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void Indices_are_inside_the_vertex_range()
    {
        var failures = new List<string>();
        foreach (string mesh in SheetMeshes())
        {
            byte[] raw = ReadAsset(mesh);
            int vertexCount = IntField(raw, "m_VertexCount", mesh);
            int format = IntField(raw, "m_IndexFormat", mesh);
            uint[] indices = Indices(HexField(raw, "m_IndexBuffer", mesh), mesh, format);
            Assert.IsNotEmpty(indices, Path.GetFileName(mesh) + ": empty index buffer");
            uint max = 0;
            for (int i = 0; i < indices.Length; i++)
                if (indices[i] > max)
                    max = indices[i];
            if (max >= vertexCount)
                failures.Add(Path.GetFileName(mesh) + ": index " + max + " >= vertexCount " + vertexCount);
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void Positions_and_normals_are_finite()
    {
        var failures = new List<string>();
        foreach (string mesh in SheetMeshes())
        {
            byte[] raw = ReadAsset(mesh);
            int vertexCount = IntField(raw, "m_VertexCount", mesh);
            ReadVertexStream(raw, mesh, vertexCount, out Vector3[] positions, out Vector3[] normals, out bool hasNormals);
            for (int i = 0; i < vertexCount; i++)
            {
                if (!IsFinite(positions[i]) || (hasNormals && !IsFinite(normals[i])))
                {
                    failures.Add(Path.GetFileName(mesh) + ": vertex " + i + " position " + positions[i]
                        + (hasNormals ? " normal " + normals[i] : ""));
                    break;
                }
            }
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    /// <summary>
    /// A terrain triangle covers at most one quad, so in grid units every edge spans at most
    /// one step on X and one on Z. Short edges (a sliver at a hidden quad) are fine; a long
    /// edge is the needle a wrapped 16-bit index produces. Triangle count must also equal the
    /// sheet's quads times two unless the official bitmap hides quads.
    /// </summary>
    [Test]
    public void Triangles_are_grid_quads_not_needles()
    {
        var failures = new List<string>();
        foreach (string mesh in SheetMeshes())
        {
            byte[] raw = ReadAsset(mesh);
            int vertexCount = IntField(raw, "m_VertexCount", mesh);
            int format = IntField(raw, "m_IndexFormat", mesh);
            ReadVertexStream(raw, mesh, vertexCount, out Vector3[] positions, out _, out _);
            uint[] indices = Indices(HexField(raw, "m_IndexBuffer", mesh), mesh, format);

            int sidesX;
            int sidesZ;
            float stepX;
            float stepZ;
            if (!DeriveGrid(positions, out sidesX, out sidesZ, out stepX, out stepZ))
            {
                failures.Add(Path.GetFileName(mesh) + ": position grid is not a regular sheet");
                continue;
            }

            int badTriangles = 0;
            int firstBad = -1;
            int degenerate = 0;
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                Vector3 a = positions[indices[t]];
                Vector3 b = positions[indices[t + 1]];
                Vector3 c = positions[indices[t + 2]];
                if (!EdgeWithin(a, b, stepX, stepZ) || !EdgeWithin(b, c, stepX, stepZ) || !EdgeWithin(a, c, stepX, stepZ))
                {
                    badTriangles++;
                    if (firstBad < 0)
                        firstBad = t / 3;
                }
                if (Mathf.Abs((b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x)) <= 1e-12f)
                    degenerate++;
            }

            if (badTriangles > 0)
            {
                failures.Add(Path.GetFileName(mesh) + ": " + badTriangles + " of " + (indices.Length / 3)
                    + " triangles span more than one grid step (first at triangle " + firstBad
                    + "); that is the wrapped-index needle pattern");
            }
            if (degenerate > 0)
                failures.Add(Path.GetFileName(mesh) + ": " + degenerate + " zero-area triangles");
            if ((indices.Length / 3) > (sidesX - 1) * (sidesZ - 1) * 2)
            {
                failures.Add(Path.GetFileName(mesh) + ": " + (indices.Length / 3) + " triangles exceed the "
                    + (sidesX - 1) + "x" + (sidesZ - 1) + " quad budget");
            }
        }
        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    /// <summary>Vertex sides and per-axis step from the distinct X/Z values of the sheet.</summary>
    static bool DeriveGrid(Vector3[] positions, out int sidesX, out int sidesZ, out float stepX, out float stepZ)
    {
        var xs = new List<float>();
        var zs = new List<float>();
        for (int i = 0; i < positions.Length; i++)
        {
            if (!Contains(xs, positions[i].x))
                xs.Add(positions[i].x);
            if (!Contains(zs, positions[i].z))
                zs.Add(positions[i].z);
        }
        sidesX = xs.Count;
        sidesZ = zs.Count;
        stepX = 0f;
        stepZ = 0f;
        if (sidesX < 2 || sidesZ < 2)
            return false;
        xs.Sort();
        zs.Sort();
        stepX = (xs[xs.Count - 1] - xs[0]) / (sidesX - 1);
        stepZ = (zs[zs.Count - 1] - zs[0]) / (sidesZ - 1);
        return stepX > 0f && stepZ > 0f;
    }

    static bool Contains(List<float> values, float value)
    {
        for (int i = 0; i < values.Count; i++)
            if (values[i] == value)
                return true;
        return false;
    }

    static bool EdgeWithin(Vector3 from, Vector3 to, float stepX, float stepZ)
    {
        if (!IsFinite(from) || !IsFinite(to))
            return false;
        // 1.5 steps tolerates float noise in the 1/255 grid while still failing a wrapped
        // index, whose span is tens to hundreds of steps.
        return Mathf.Abs(from.x - to.x) <= stepX * 1.5f
            && Mathf.Abs(from.z - to.z) <= stepZ * 1.5f;
    }

    static string TerrainMapAssetPath(string infoPath)
    {
        foreach (string raw in File.ReadAllLines(infoPath))
        {
            string line = raw.Trim();
            if (!line.StartsWith("TerrainMap=", StringComparison.Ordinal))
                continue;
            var match = System.Text.RegularExpressions.Regex.Match(line, @"Texture'([^']+)'");
            Assert.IsTrue(match.Success, infoPath + ": TerrainMap has no Texture'Package.Name'");
            string[] parts = match.Groups[1].Value.Split('.');
            Assert.GreaterOrEqual(parts.Length, 2, infoPath + ": TerrainMap is not Package.Name");
            return Path.Combine("Assets", "Resources", "Data", "Textures", parts[0], "Height." + parts[parts.Length - 1] + ".bmp");
        }
        Assert.Fail(infoPath + ": no TerrainMap line");
        return null;
    }
}
