using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #1855 Town of Gludio (19_21): terrain hole bitmap, DrawScale3D placement, face-audit,
/// and brush-bake winding stamp guards (code PR 1 — rebake lands in PR 2).
/// </summary>
public sealed class Gludio19_21TownTile1855EditModeTests
{
    const string TileId = "19_21";
    const string TileAssetFolder = "Assets/Resources/Data/Maps/19_21";
    const int BitmapWords = L2TerrainInfoParser.QuadVisibilityWordCount;
    const int RetailVertexSide = 257;
    const int RetailQuadSide = 256;
    const int ExpectedHiddenQuads = 1191;
    const int ExpectedDrawScale3DActors = 24;

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static string TileDir => Path.Combine(Application.dataPath, "Resources/Data/Maps", TileId);
    static string MeshPath => Path.Combine(TileDir, TileId + "_Mesh.asset");
    static string DataRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    static string PlacementT3dPath()
    {
        L2MetaDump placementDump = L2MetaDumpResolver.Resolve(RepoRoot, TileId);
        return L2MetaDumpResolver.RequireT3dPath(placementDump);
    }

    [Test]
    public void Retail_QuadVisibilityBitmap_hides_1191_quads_on_19_21()
    {
        int[] words = ReadBitmapWords(PlacementT3dPath());
        int hidden = 0;
        for (int z = 0; z < RetailQuadSide; z++)
        {
            for (int x = 0; x < RetailQuadSide; x++)
            {
                if (!L2TerrainInfoParser.IsUnityQuadVisible(words, x, z))
                    hidden++;
            }
        }

        Assert.AreEqual(ExpectedHiddenQuads, hidden,
            "retail Gludio terrain hole count; update guard if the official dump changes");
    }

    [Test]
    public void Shipped_19_21_terrain_sheet_matches_visibility_bitmap()
    {
        Assert.IsTrue(File.Exists(MeshPath), "missing shipped sheet mesh " + MeshPath);
        int[] words = ReadBitmapWords(PlacementT3dPath());
        HashSet<int> hiddenByBitmap = HiddenBitmapQuads(words);
        Assert.AreEqual(ExpectedHiddenQuads, hiddenByBitmap.Count);

        byte[] raw = File.ReadAllBytes(MeshPath);
        int vertexCount = IntField(raw, "m_VertexCount", MeshPath);
        int format = IntField(raw, "m_IndexFormat", MeshPath);
        Assert.AreEqual(RetailVertexSide * RetailVertexSide, vertexCount);

        ReadPositions(raw, vertexCount, out Vector3[] positions);
        uint[] indices = Indices(HexField(raw, "m_IndexBuffer", MeshPath), MeshPath, format);
        HashSet<int> present = DrawnRetailQuads(positions, indices, vertexCount);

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
                    resurrected.Add("quad (" + qx + "," + qz + ") hidden in bitmap but drawn in mesh");
                else if (!hidden && !hasTriangles)
                    droppedVisible.Add("quad (" + qx + "," + qz + ") visible in bitmap but missing from mesh");
            }
        }

        Assert.IsEmpty(resurrected, "bitmap-vs-mesh mismatches (resurrected holes):\n" + string.Join("\n", resurrected));
        Assert.IsEmpty(droppedVisible, "bitmap-vs-mesh mismatches (dropped quads):\n" + string.Join("\n", droppedVisible));
    }

    [Test]
    public void Gludio_t3d_carries_24_DrawScale3D_actors_without_degenerate_prefab_scales()
    {
        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(TileId);
        int drawScale3DCount = 0;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            if (dump.staticMeshes[i].hasDrawScale3D)
                drawScale3DCount++;
        }

        Assert.AreEqual(ExpectedDrawScale3DActors, drawScale3DCount,
            TileId + ".t3d DrawScale3D row count");

        string prefabPath = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(TileId);
        string yaml = File.ReadAllText(prefabPath);
        Assert.IsFalse(
            yaml.Contains("m_LocalScale: {x: -1, y: 0, z: 0}"),
            TileId + " StaticMeshes.prefab still has degenerate DrawScale3D mirror scale (Y/Z collapsed)");
        Assert.IsFalse(
            yaml.Contains("m_LocalScale: {x: 1, y: -1, z: 0}"),
            TileId + " StaticMeshes.prefab still has degenerate non-uniform DrawScale3D scale");
    }

    [Test]
    public void DrawScale3D_negative_and_non_uniform_axes_map_without_zeroing_other_axes()
    {
        Vector3 partialX = L2MetaDataUtils.ParseDrawScale3D("DrawScale3D=(X=-1.000000)");
        Assert.AreEqual(-1f, partialX.x, 0.0001f);
        Assert.AreEqual(1f, partialX.y, 0.0001f);
        Assert.AreEqual(1f, partialX.z, 0.0001f);

        L2StaticMeshActor dump = L2T3dStaticMeshActorImporter.GetL2StaticMeshActor(TileId);
        L2StaticMesh yMirror = null;
        for (int i = 0; i < dump.staticMeshes.Count; i++)
        {
            L2StaticMesh sm = dump.staticMeshes[i];
            if (sm.hasDrawScale3D && Mathf.Abs(sm.drawScale3D.y + 1f) < 0.0001f && sm.drawScale3D.x > 0.9f)
            {
                yMirror = sm;
                break;
            }
        }

        Assert.IsNotNull(yMirror, TileId + " t3d must include at least one DrawScale3D=(Y=-1) actor for non-uniform guard");
        L2Ue2ActorXform.Pose pose = L2Ue2ActorXform.Evaluate(
            new Vector3(yMirror.x, yMirror.y, yMirror.z),
            yMirror.eulerAngles,
            yMirror.prePivot,
            yMirror.sawDrawScale ? yMirror.scaleX : L2StaticMesh.Ue2DefaultDrawScale,
            yMirror.drawScale3D,
            yMirror.hasDrawScale3D,
            L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees,
            Quaternion.identity,
            Vector3.one,
            yMirror.actorName);
        Assert.Less(Mathf.Abs(pose.localScale.y + 1f), 0.001f,
            "non-uniform DrawScale3D Y=-1 must land on local Y without zeroing X/Z");
        Assert.Greater(Mathf.Abs(pose.localScale.x), 0.001f);
        Assert.Greater(Mathf.Abs(pose.localScale.z), 0.001f);
    }

    [Test]
    public void Face_audit_reports_no_culled_two_sided_materials_on_19_21()
    {
        List<L2TileFaceAudit.Record> audit = L2TileFaceAudit.AuditTile(DataRoot, TileId);
        List<L2TileFaceAudit.Record> culled = audit.FindAll(r => r.kind == "culled-two-sided");
        Assert.AreEqual(0, culled.Count,
            "19_21 still has culled TwoSided materials: " + string.Join(", ", culled.ConvertAll(r => r.subject)));
    }

    [Test]
    public void Committed_19_21_brush_bake_is_stale_until_winding_emitter_rebake()
    {
        string t3dPath = PlacementT3dPath();
        Assert.IsTrue(File.Exists(t3dPath), "missing " + t3dPath);
        var brushes = L2T3DBrushParser.ParseFile(t3dPath);
        string stale = L2BspBrushBakeStamp.StaleReason(TileAssetFolder, brushes, ProjectRoot);
        Assert.IsNotNull(stale, "pre-PR2 stamp should be stale once windingEmitterVersion ships");
        StringAssert.Contains("windingEmitterVersion", stale);
        StringAssert.Contains(TileId, stale);
    }

    static HashSet<int> HiddenBitmapQuads(int[] words)
    {
        var hidden = new HashSet<int>();
        for (int qz = 0; qz < RetailQuadSide; qz++)
        {
            for (int qx = 0; qx < RetailQuadSide; qx++)
            {
                if (!L2TerrainInfoParser.IsUnityQuadVisible(words, qx, qz))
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
            if (!L2TerrainInfoParser.TryParseQuadVisibilityLine(line, out int index, out int word))
                continue;
            words[index] = word;
        }

        Assert.AreEqual(BitmapWords, words.Count, path + ": QuadVisibilityBitmap must have 2048 words");
        return L2TerrainInfoParser.FinalizeQuadVisibility(path, words);
    }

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
        Assert.AreEqual(vertexCount * stride, data.Length, MeshPath + ": vertex stream size");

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