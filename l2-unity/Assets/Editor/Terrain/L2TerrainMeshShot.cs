#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Before/after capture for the terrain grid fix: a plan-view (X/Z) plot of the tile sheet's
/// triangle edges, painted from the serialized mesh itself. A wrapped 16-bit index makes a
/// triangle whose corners are far apart in sheet space, and those spans are drawn in red.
/// No camera or graphics device is involved, so it is identical in batchmode and in the editor.
///
/// Batchmode:
///   FINEAGE_SHOT_OLD_ASSET=/tmp/16_24_Mesh.old.asset \
///   -executeMethod L2TerrainMeshShot.BeforeAfter
/// </summary>
public static class L2TerrainMeshShot
{
    const string Tile = "16_24";
    const int Size = 1400;
    const int PixelsPerCell = 4;
    const float SpanCells = 1.5f;

    static readonly Color32 Background = new Color32(16, 20, 30, 255);
    static readonly Color32 EdgeOk = new Color32(90, 120, 96, 255);
    static readonly Color32 EdgeNeedle = new Color32(255, 64, 32, 255);

    public static void BeforeAfter()
    {
        string oldPath = Environment.GetEnvironmentVariable("FINEAGE_SHOT_OLD_ASSET");
        if (string.IsNullOrEmpty(oldPath) || !File.Exists(oldPath))
        {
            Debug.LogError("[terrain-shot] FINEAGE_SHOT_OLD_ASSET is not set to an existing dump: " + oldPath);
            EditorApplication.Exit(1);
            return;
        }

        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string outDir = Path.Combine(root, ".work", "terrain-grid-shots");
        Directory.CreateDirectory(outDir);

        int exit = 0;

        Mesh shipped = LoadDump(oldPath, Tile);
        if (shipped == null) { EditorApplication.Exit(1); return; }
        Report(shipped, "shipped " + Path.GetFileName(oldPath));
        exit |= Plot(shipped, Path.Combine(outDir, "terrain-needles-" + Tile + "-before.png"), "before");
        UnityEngine.Object.DestroyImmediate(shipped);

        Mesh baked = AssetDatabase.LoadAssetAtPath<Mesh>(
            "Assets/Resources/Data/Maps/" + Tile + "/" + Tile + "_Mesh.asset");
        if (baked == null)
        {
            Debug.LogError("[terrain-shot] baked mesh missing for " + Tile);
            EditorApplication.Exit(1);
            return;
        }
        Report(baked, "baked " + Tile + "_Mesh");
        exit |= Plot(baked, Path.Combine(outDir, "terrain-needles-" + Tile + "-after.png"), "after");

        EditorApplication.Exit(exit);
    }

    /// <summary>Shipped asset dump (text) rebuilt with the indices it actually stored.</summary>
    static Mesh LoadDump(string path, string tile)
    {
        string text = File.ReadAllText(path);
        int vertexCount = ReadInt(text, "m_VertexCount");
        int indexFormat = ReadInt(text, "m_IndexFormat");
        string vertexHex = ReadHex(text, "_typelessdata");
        string indexHex = ReadHex(text, "m_IndexBuffer");
        if (vertexCount <= 0 || vertexHex == null || indexHex == null)
        {
            Debug.LogError("[terrain-shot] " + path + " is not a serialized mesh dump");
            return null;
        }

        byte[] vdata = Hex(vertexHex);
        int stride = vdata.Length / vertexCount;
        if (stride < 12 || stride * vertexCount != vdata.Length)
        {
            Debug.LogError("[terrain-shot] " + path + " has " + vdata.Length + " vertex bytes for "
                + vertexCount + " vertices (stride " + stride + "), cannot read positions");
            return null;
        }

        var positions = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            int o = i * stride;
            positions[i] = new Vector3(
                BitConverter.ToSingle(vdata, o),
                BitConverter.ToSingle(vdata, o + 4),
                BitConverter.ToSingle(vdata, o + 8));
        }

        byte[] idata = Hex(indexHex);
        int[] indices;
        if (indexFormat == 0)
        {
            int n = idata.Length / 2;
            indices = new int[n];
            for (int i = 0; i < n; i++) indices[i] = BitConverter.ToUInt16(idata, i * 2);
        }
        else
        {
            int n = idata.Length / 4;
            indices = new int[n];
            for (int i = 0; i < n; i++) indices[i] = (int)BitConverter.ToUInt32(idata, i * 4);
        }

        Mesh mesh = new Mesh();
        // Format first: a 65,536-vertex sheet does not fit 16-bit indices, which is the bug.
        mesh.indexFormat = indexFormat == 0 ? IndexFormat.UInt16 : IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetTriangles(indices, 0, true);
        mesh.RecalculateBounds();
        mesh.name = tile + "_Mesh_shipped";
        return mesh;
    }

    static int Plot(Mesh mesh, string path, string tag)
    {
        Vector3[] v = mesh.vertices;
        int[] t = mesh.triangles;
        var pixels = new Color32[Size * Size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Background;

        // One sheet is the unit square in local X/Z; a valid cell step is 1/(W-1).
        float cell = 1f / (Mathf.Round(Mathf.Sqrt(v.Length)) - 1f);
        float spanLimit = SpanCells * cell;

        int needles = 0, degenerate = 0, outOfRange = 0;
        float maxDelta = 0f;
        for (int i = 0; i < t.Length; i += 3)
        {
            int i0 = t[i], i1 = t[i + 1], i2 = t[i + 2];
            if (i0 >= v.Length || i1 >= v.Length || i2 >= v.Length) { outOfRange++; continue; }

            float d = Mathf.Max(
                Mathf.Max(Mathf.Abs(v[i1].x - v[i0].x), Mathf.Abs(v[i2].x - v[i0].x)),
                Mathf.Max(Mathf.Abs(v[i1].z - v[i0].z), Mathf.Abs(v[i2].z - v[i0].z)));
            maxDelta = Mathf.Max(maxDelta, d);
            if (d == 0f) degenerate++;
            bool needle = d > spanLimit;
            if (needle) needles++;
            Color32 colour = needle ? EdgeNeedle : EdgeOk;

            Line(pixels, v[i0], v[i1], colour);
            Line(pixels, v[i1], v[i2], colour);
            Line(pixels, v[i2], v[i0], colour);
        }

        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        Debug.Log("[terrain-shot] " + tag + ": verts " + v.Length + ", tris " + t.Length / 3
            + ", needle tris " + needles + ", degenerate " + degenerate + ", out-of-range " + outOfRange
            + ", max in-sheet delta " + maxDelta.ToString("F6", CultureInfo.InvariantCulture)
            + " (limit " + spanLimit.ToString("F6", CultureInfo.InvariantCulture) + ")");
        Debug.Log("[terrain-shot] wrote " + path);
        return 0;
    }

    static void Line(Color32[] pixels, Vector3 a, Vector3 b, Color32 colour)
    {
        int x0 = ToPixel(a.x), y0 = ToPixel(a.z);
        int x1 = ToPixel(b.x), y1 = ToPixel(b.z);
        int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            int index = y0 * Size + x0;
            if (index >= 0 && index < pixels.Length) pixels[index] = colour;
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    static int ToPixel(float unit) => Mathf.Clamp(Mathf.RoundToInt(unit * (Size - 1)), 0, Size - 1);

    static void Report(Mesh mesh, string label)
    {
        Debug.Log("[terrain-shot] " + label + " topology: indexFormat " + mesh.indexFormat
            + ", verts " + mesh.vertexCount + ", tris " + mesh.triangles.Length / 3);
    }

    static int ReadInt(string text, string key)
    {
        Match m = Regex.Match(text, "^ *" + key + ": *(\\d+) *$", RegexOptions.Multiline);
        return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
    }

    static string ReadHex(string text, string key)
    {
        Match m = Regex.Match(text, "^ *" + key + ": *([0-9a-fA-F]*) *$", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value : null;
    }

    static byte[] Hex(string hex)
    {
        byte[] bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return bytes;
    }
}
#endif
