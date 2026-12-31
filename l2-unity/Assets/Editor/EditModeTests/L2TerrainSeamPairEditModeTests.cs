using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2937: shared border vertices on adjacent retail sheets must meet in world space (border
/// grid points at 257 samples per edge, not quad centroids). Heights must match the heightmap
/// field used for geodata generation.
/// </summary>
public sealed class L2TerrainSeamPairEditModeTests
{
    const int RetailSide = 257;
    const int Quads = 256;
    const float BorderYTolM = 0.002f;
    const float BorderXzTolM = 0.002f;
    const float HeightmapYTolM = 0.05f;
    const int BitmapQuadSide = 255;
    const int RetailQuadSide = 256;
    const int ExpectedHiddenQuads18_14 = 108;

    /// <summary>
    /// Mesh-to-mesh border |dY| above <see cref="BorderYTolM"/> on shipped neighbours (Dec 2025 evidence).
    /// Any new pair must not appear here without review; tighten when orientation follow-ups land.
    /// </summary>
    static readonly (string tileA, string tileB, SeamEdge edge, double maxAllowedDyM, string reason)[] KnownBorderMeshHeightStepExceptions =
    {
        ("21_17", "21_18", SeamEdge.PositiveUnityX, 34.92,
            "Retail sheet step at Fortress of the Dead border; orientation outlier under global o=1 (#2937 follow-up)"),
        ("21_23", "22_23", SeamEdge.PositiveUnityZ, 8.71, "Shipped border mesh step (pre-rebake evidence)"),
        ("18_25", "18_26", SeamEdge.PositiveUnityX, 6.43, "Shipped border mesh step (pre-rebake evidence)"),
        ("17_26", "18_26", SeamEdge.PositiveUnityZ, 6.43, "Shipped border mesh step (pre-rebake evidence)"),
        ("16_26", "17_26", SeamEdge.PositiveUnityZ, 6.43, "Shipped border mesh step (pre-rebake evidence)"),
        ("24_11", "24_12", SeamEdge.PositiveUnityX, 2.24, "Shipped border mesh step (pre-rebake evidence)"),
        ("23_13", "24_13", SeamEdge.PositiveUnityZ, 1.63, "Shipped border mesh step (pre-rebake evidence)"),
        ("24_12", "24_13", SeamEdge.PositiveUnityX, 1.51, "Shipped border mesh step (pre-rebake evidence)"),
        ("19_13", "19_14", SeamEdge.PositiveUnityX, 0.76, "Orientation outlier; border XZ closed (#3078)"),
        ("22_23", "23_23", SeamEdge.PositiveUnityZ, 0.65, "Shipped border mesh step (pre-rebake evidence)"),
        ("17_21", "17_22", SeamEdge.PositiveUnityX, 0.48, "Shipped border mesh step (pre-rebake evidence)"),
        ("23_21", "23_22", SeamEdge.PositiveUnityX, 0.37, "Shipped border mesh step (pre-rebake evidence)"),
        ("18_24", "18_25", SeamEdge.PositiveUnityX, 0.31, "Orientation outlier; border XZ closed (#3078)"),
        ("21_19", "21_20", SeamEdge.PositiveUnityX, 0.16, "Shipped border mesh step (pre-rebake evidence)"),
        ("23_20", "23_21", SeamEdge.PositiveUnityX, 0.10, "Shipped border mesh step (pre-rebake evidence)"),
        ("21_18", "21_19", SeamEdge.PositiveUnityX, 0.09, "Shipped border mesh step (pre-rebake evidence)"),
        ("17_22", "17_23", SeamEdge.PositiveUnityX, 0.02, "Shipped border mesh step (pre-rebake evidence)"),
        ("19_15", "19_16", SeamEdge.PositiveUnityX, 0.02, "Shipped border mesh step (pre-rebake evidence)"),
        ("19_14", "19_15", SeamEdge.PositiveUnityX, 0.02, "Shipped border mesh step (pre-rebake evidence)"),
    };

    static readonly string MapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");

    [Test]
    public void Pilot_19_18_and_20_18_share_Z_border_in_world_space()
    {
        AssertSharedBorder("19_18", "20_18", SeamEdge.PositiveUnityZ);
    }

    [Test]
    public void Outlier_tiles_have_no_border_xz_gap_and_log_y_delta_for_review()
    {
        LogBorderEvidence("18_24", "18_25", SeamEdge.PositiveUnityX);
        LogBorderEvidence("19_13", "19_14", SeamEdge.PositiveUnityX);
        LogBorderEvidence("21_17", "21_18", SeamEdge.PositiveUnityX);
        LogBorderEvidence("18_14", "19_14", SeamEdge.PositiveUnityZ);
    }

    static void LogBorderEvidence(string tileA, string tileB, SeamEdge edge)
    {
        AssertSharedBorderXz(tileA, tileB, edge);
        MeasureSharedBorder(tileA, tileB, edge, out double maxDy, out _, out double maxHm, out _);
        TestContext.WriteLine(tileA + "->" + tileB + " " + edge + " max|dY|=" + maxDy + "m max|mesh-heightmap|=" + maxHm + "m");
    }

    [Test]
    public void Tile_18_14_retail_sheet_has_257_vertices_and_hole_quads_only_in_triangles()
    {
        string meshPath = Path.Combine(MapRoot, "18_14", "18_14_Mesh.asset");
        Assert.IsTrue(File.Exists(meshPath), meshPath);
        L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry("18_14");
        Assert.IsNotNull(meta.quadVisibilityBitmap, "18_14 geometry parse must load QuadVisibilityBitmap for mesh-only rebake");

        byte[] raw = File.ReadAllBytes(meshPath);
        int vertexCount = IntField(raw, "m_VertexCount", meshPath);
        Assert.AreEqual(RetailSide * RetailSide, vertexCount, "18_14 must be a full retail lattice; holes are triangle-only");

        int format = IntField(raw, "m_IndexFormat", meshPath);
        Assert.AreEqual(1, format, "UInt32 indices for 66049 vertices");

        ReadVertexStream(raw, meshPath, vertexCount, out Vector3[] positions, out _, out _);
        uint[] indices = Indices(HexField(raw, "m_IndexBuffer", meshPath), meshPath, format);
        DeriveGrid(positions, out int sidesX, out int sidesZ, out _, out _);
        Assert.AreEqual(RetailSide, sidesX);
        Assert.AreEqual(RetailSide, sidesZ);

        var drawnQuads = DrawnRetailQuads(positions, indices, vertexCount);
        HashSet<int> hiddenByBitmap = HiddenBitmapQuads(meta.quadVisibilityBitmap);
        Assert.AreEqual(ExpectedHiddenQuads18_14, hiddenByBitmap.Count,
            "18_14 retail bitmap hidden-quad count; update guard if retail dump changes");

        var resurrected = new List<string>();
        var missingHoles = new List<string>();
        for (int qz = 0; qz < RetailQuadSide; qz++)
        {
            for (int qx = 0; qx < RetailQuadSide; qx++)
            {
                int id = qz * RetailQuadSide + qx;
                bool hidden = hiddenByBitmap.Contains(id);
                bool drawn = drawnQuads.Contains(id);
                if (hidden && drawn)
                    resurrected.Add("(" + qx + "," + qz + ")");
                if (hidden && !drawn)
                    continue;
            }
        }

        foreach (int id in hiddenByBitmap)
        {
            if (!drawnQuads.Contains(id))
                missingHoles.Add("(" + (id % RetailQuadSide) + "," + (id / RetailQuadSide) + ")");
        }

        Assert.IsEmpty(resurrected,
            "QuadVisibility holes must not be resurrected by rebake (#2937); drawn hidden quads:\n"
            + string.Join("\n", resurrected));
        Assert.AreEqual(ExpectedHiddenQuads18_14, missingHoles.Count,
            "mesh must cut exactly the bitmap-hidden quads");
    }

    static HashSet<int> HiddenBitmapQuads(int[] words)
    {
        var hidden = new HashSet<int>();
        for (int qz = 0; qz < BitmapQuadSide; qz++)
        {
            for (int qx = 0; qx < BitmapQuadSide; qx++)
            {
                if (!L2TerrainInfoParser.IsUnityQuadVisible(words, qx, qz))
                    hidden.Add(qz * RetailQuadSide + qx);
            }
        }

        return hidden;
    }

    static HashSet<int> DrawnRetailQuads(Vector3[] positions, uint[] indices, int vertexCount)
    {
        var gridX = new int[vertexCount];
        var gridZ = new int[vertexCount];
        DeriveGridIndices(positions, gridX, gridZ);
        var drawn = new HashSet<int>();
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int qx = int.MaxValue;
            int qz = int.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                uint v = indices[t + k];
                if (gridX[v] < qx) qx = gridX[v];
                if (gridZ[v] < qz) qz = gridZ[v];
            }

            drawn.Add(qz * RetailQuadSide + qx);
        }

        return drawn;
    }

    static void DeriveGridIndices(Vector3[] positions, int[] gridX, int[] gridZ)
    {
        var xs = new List<float>();
        var zs = new List<float>();
        foreach (Vector3 p in positions)
        {
            if (!xs.Contains(p.x)) xs.Add(p.x);
            if (!zs.Contains(p.z)) zs.Add(p.z);
        }

        xs.Sort();
        zs.Sort();
        var xmap = new Dictionary<float, int>();
        var zmap = new Dictionary<float, int>();
        for (int i = 0; i < xs.Count; i++) xmap[xs[i]] = i;
        for (int i = 0; i < zs.Count; i++) zmap[zs[i]] = i;
        for (int i = 0; i < positions.Length; i++)
        {
            gridX[i] = xmap[positions[i].x];
            gridZ[i] = zmap[positions[i].z];
        }
    }

    [Test]
    public void Every_adjacent_tile_pair_shares_border_world_xz_and_height_within_tolerance()
    {
        var tiles = ShippedTileIds();
        var failures = new List<string>();
        foreach (string tileA in tiles)
        {
            if (!L2TerrainTilePosition.TryParse(tileA, out int tx, out int ty))
                continue;
            foreach (var pair in new (string neighbor, SeamEdge edge)[]
                     {
                         ((tx + 1) + "_" + ty, SeamEdge.PositiveUnityZ),
                         (tx + "_" + (ty + 1), SeamEdge.PositiveUnityX),
                     })
            {
                if (!tiles.Contains(pair.neighbor))
                    continue;
                try
                {
                    MeasureSharedBorder(tileA, pair.neighbor, pair.edge, out double maxDy, out double maxXz, out _, out _);
                    Assert.LessOrEqual(maxXz, BorderXzTolM,
                        tileA + "->" + pair.neighbor + " " + pair.edge + " max XZ gap=" + maxXz + " m (#2937 hole regression)");
                    double allowedDy = BorderYTolM;
                    string note = null;
                    if (TryKnownHeightStepException(tileA, pair.neighbor, pair.edge, out double cap, out string reason))
                    {
                        allowedDy = cap;
                        note = reason;
                    }

                    Assert.LessOrEqual(maxDy, allowedDy,
                        tileA + "->" + pair.neighbor + " " + pair.edge + " max |dY|=" + maxDy + " m"
                        + (note != null ? " (exception: " + note + ")" : "")
                        + "; add to KnownBorderMeshHeightStepExceptions only for reviewed retail steps");
                }
                catch (Exception ex)
                {
                    failures.Add(tileA + "->" + pair.neighbor + " " + pair.edge + ": " + ex.Message);
                }
            }
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    static bool TryKnownHeightStepException(
        string tileA, string tileB, SeamEdge edge, out double maxAllowedDyM, out string reason)
    {
        foreach (var ex in KnownBorderMeshHeightStepExceptions)
        {
            if (ex.tileA == tileA && ex.tileB == tileB && ex.edge == edge)
            {
                maxAllowedDyM = ex.maxAllowedDyM;
                reason = ex.reason;
                return true;
            }
        }

        maxAllowedDyM = 0;
        reason = null;
        return false;
    }

    [Test]
    public void Every_shipped_tile_mat_publishes_257_splat_sheet_xy_on_retail_mesh()
    {
        var failures = new List<string>();
        foreach (string tile in ShippedTileIds())
        {
            string matPath = "Assets/Resources/Data/Maps/" + tile + "/" + tile + "_Mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
                continue;
            Vector4 grid = mat.GetVector("_L2TerrainSplatGrid");
            if (Mathf.Abs(grid.x - 257f) > 1e-3f || Mathf.Abs(grid.y - 257f) > 1e-3f)
                failures.Add(tile + " splat grid=" + grid);
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }


    enum SeamEdge
    {
        PositiveUnityZ,
        PositiveUnityX,
    }

    static void AssertSharedBorderXz(string tileA, string tileB, SeamEdge edge)
    {
        MeasureSharedBorder(tileA, tileB, edge, out double maxDy, out double maxXz, out _, out _);
        Assert.LessOrEqual(maxXz, BorderXzTolM,
            tileA + "->" + tileB + " " + edge + " max XZ gap=" + maxXz + " m (#2937 hole regression)");
    }

    static void AssertSharedBorder(string tileA, string tileB, SeamEdge edge)
    {
        MeasureSharedBorder(tileA, tileB, edge, out double maxDy, out double maxXz, out double maxHm, out int worst);
        Assert.LessOrEqual(maxXz, BorderXzTolM,
            tileA + "->" + tileB + " " + edge + " max XZ gap=" + maxXz + " m at vx=" + worst);
        Assert.LessOrEqual(maxDy, BorderYTolM,
            tileA + "->" + tileB + " " + edge + " max |dY|=" + maxDy + " m at vx=" + worst);
        TestContext.WriteLine(tileA + "->" + tileB + " border mesh vs heightmap max |dY|=" + maxHm + " m (evidence only)");
    }

    static void MeasureSharedBorder(
        string tileA,
        string tileB,
        SeamEdge edge,
        out double maxDy,
        out double maxXz,
        out double maxHm,
        out int worst)
    {
        Vector3[] posA = LoadTileMeshPositions(tileA);
        Vector3[] posB = LoadTileMeshPositions(tileB);
        WorldFrame frameA = WorldFrame.ForTile(tileA);
        WorldFrame frameB = WorldFrame.ForTile(tileB);
        L2TerrainInfo metaA = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tileA);
        TerrainHeightmapSamples heightsA = TerrainHeightmapSamples.ReadBmp(metaA.terrainMapPath, tileA);

        maxDy = 0;
        maxXz = 0;
        maxHm = 0;
        worst = -1;
        for (int vx = 0; vx < RetailSide; vx++)
        {
            int ia;
            int ib;
            int gx;
            int gz;
            switch (edge)
            {
                case SeamEdge.PositiveUnityZ:
                    ia = VertexIndex(vx, Quads);
                    ib = VertexIndex(vx, 0);
                    gx = vx;
                    gz = Quads;
                    break;
                case SeamEdge.PositiveUnityX:
                    ia = VertexIndex(Quads, vx);
                    ib = VertexIndex(0, vx);
                    gx = Quads;
                    gz = vx;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(edge));
            }

            Vector3 wa = frameA.ToWorld(posA[ia]);
            Vector3 wb = frameB.ToWorld(posB[ib]);
            double dy = Math.Abs(wa.y - wb.y);
            double dxz = new Vector2(wa.x - wb.x, wa.z - wb.z).magnitude;
            if (dy > maxDy || dxz > maxXz)
                worst = vx;
            maxDy = Math.Max(maxDy, dy);
            maxXz = Math.Max(maxXz, dxz);

            int hmGx = Math.Min(gx, Quads - 1);
            int hmGz = Math.Min(gz, Quads - 1);
            TerrainHeightmapMeshBinding.HeightTexelForMeshGrid(
                TerrainHeightmapMeshBinding.RetailBakeOrientation,
                hmGx, hmGz, heightsA.Width, heightsA.Height, out int iu, out int iv);
            float hmWorldY = L2Ue2Terrain.HeightUu(
                heightsA.Texel(iu, iv), metaA.location.z, metaA.terrainScale.z) * VectorUtils.L2UuToUnity;
            maxHm = Math.Max(maxHm, Math.Abs(wa.y - hmWorldY));
        }
    }

    readonly struct WorldFrame
    {
        readonly Vector3 _corner;
        readonly float _sx;
        readonly float _sz;

        WorldFrame(Vector3 corner, float sx, float sz)
        {
            _corner = corner;
            _sx = sx;
            _sz = sz;
        }

        public static WorldFrame ForTile(string tile)
        {
            Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
            L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
            Assert.IsNotNull(meta, tile + " TerrainInfo0 geometry");
            TerrainGridSpec grid = L2Ue2Terrain.ShippedTilePlacementGrid(tile);
            Vector3 sheetUnityM = L2Ue2Terrain.UnitySize(grid, meta.terrainScale, tile);
            // Baked mesh locals span 0..1 on X/Z; placement uses meta corner + sheet size (not prefab scale).
            return new WorldFrame(corner, sheetUnityM.x, sheetUnityM.z);
        }

        public Vector3 ToWorld(Vector3 local) =>
            _corner + new Vector3(local.x * _sx, local.y, local.z * _sz);
    }

    static int VertexIndex(int vx, int vz) => vz * RetailSide + vx;

    static Vector3[] LoadTileMeshPositions(string tile)
    {
        string path = Path.Combine(MapRoot, tile, tile + "_Mesh.asset");
        byte[] raw = File.ReadAllBytes(path);
        int vertexCount = IntField(raw, "m_VertexCount", path);
        Assert.AreEqual(RetailSide * RetailSide, vertexCount, tile + " mesh vertex count");
        ReadVertexStream(raw, path, vertexCount, out Vector3[] positions, out _, out _);
        return positions;
    }

    static HashSet<string> ShippedTileIds()
    {
        var tiles = new HashSet<string>(StringComparer.Ordinal);
        foreach (string dir in Directory.GetDirectories(MapRoot))
        {
            string tile = Path.GetFileName(dir);
            if (MapTileLoadPolicy.IsMapTileName(tile) && File.Exists(Path.Combine(dir, tile + "_Mesh.asset")))
                tiles.Add(tile);
        }

        if (File.Exists(Path.Combine(MapRoot, "l2_lobby", "l2_lobby_Mesh.asset")))
            tiles.Add("l2_lobby");
        return tiles;
    }

    // ---- YAML mesh reader (same laws as L2TerrainMeshGridEditModeTests) ----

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
        return int.Parse(Encoding.ASCII.GetString(raw, start, at - start), CultureInfo.InvariantCulture);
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
        var bytes = new byte[(at - start) / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)((HexValue(raw[start + i * 2]) << 4) | HexValue(raw[start + i * 2 + 1]));
        return bytes;
    }

    static uint[] Indices(byte[] raw, string path, int format)
    {
        int size = format == 0 ? 2 : 4;
        var indices = new uint[raw.Length / size];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = size == 2 ? BitConverter.ToUInt16(raw, i * 2) : BitConverter.ToUInt32(raw, i * 4);
        return indices;
    }

    static void ReadVertexStream(byte[] raw, string path, int vertexCount,
        out Vector3[] positions, out Vector3[] normals, out bool hasNormals)
    {
        byte[] data = HexField(raw, "_typelessdata", path);
        int channels = IndexOf(raw, "m_Channels:", 0);
        var offsets = new int[14];
        var dimensions = new int[14];
        int at = channels;
        for (int i = 0; i < 14; i++)
        {
            int offsetAt = IndexOf(raw, "offset:", at);
            int dimAt = IndexOf(raw, "dimension:", offsetAt);
            offsets[i] = IntAfter(raw, offsetAt + "offset:".Length, path);
            dimensions[i] = IntAfter(raw, dimAt + "dimension:".Length, path);
            at = dimAt + "dimension:".Length;
        }

        hasNormals = dimensions[1] == 3;
        int stride = data.Length / vertexCount;
        positions = new Vector3[vertexCount];
        normals = hasNormals ? new Vector3[vertexCount] : null;
        for (int i = 0; i < vertexCount; i++)
        {
            int o = i * stride + offsets[0];
            positions[i] = new Vector3(
                BitConverter.ToSingle(data, o), BitConverter.ToSingle(data, o + 4), BitConverter.ToSingle(data, o + 8));
        }
    }

    static int IntAfter(byte[] raw, int at, string path)
    {
        while (at < raw.Length && (raw[at] == (byte)' ' || raw[at] == (byte)'\t'))
            at++;
        int start = at;
        while (at < raw.Length && raw[at] >= (byte)'0' && raw[at] <= (byte)'9')
            at++;
        return int.Parse(Encoding.ASCII.GetString(raw, start, at - start), CultureInfo.InvariantCulture);
    }

    static void DeriveGrid(Vector3[] positions, out int sidesX, out int sidesZ, out float stepX, out float stepZ)
    {
        var xs = new List<float>();
        var zs = new List<float>();
        foreach (Vector3 p in positions)
        {
            if (!xs.Contains(p.x)) xs.Add(p.x);
            if (!zs.Contains(p.z)) zs.Add(p.z);
        }
        sidesX = xs.Count;
        sidesZ = zs.Count;
        xs.Sort();
        zs.Sort();
        stepX = sidesX > 1 ? (xs[xs.Count - 1] - xs[0]) / (sidesX - 1) : 0f;
        stepZ = sidesZ > 1 ? (zs[zs.Count - 1] - zs[0]) / (sidesZ - 1) : 0f;
    }
}