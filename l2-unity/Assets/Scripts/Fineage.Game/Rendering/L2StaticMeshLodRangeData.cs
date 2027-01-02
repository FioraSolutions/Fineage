using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Per-mesh <c>UStaticMesh.LodRange01</c> / <c>LodRange02</c> from client .usx (via extract script),
/// stored as <c>Data/Meta/World/ue2-staticmesh-lod-range.tsv</c>. Sparse: only meshes with authored ranges are listed.
/// </summary>
public static class L2StaticMeshLodRangeData
{
    public const string MeshTableRelative = "Data/Meta/World/ue2-staticmesh-lod-range.tsv";

    public readonly struct MeshLod
    {
        public readonly bool HasLodRange01;
        public readonly float LodRange01Uu;
        public readonly bool HasLodRange02;
        public readonly float LodRange02Uu;

        public MeshLod(bool hasLodRange01, float lodRange01Uu, bool hasLodRange02, float lodRange02Uu)
        {
            HasLodRange01 = hasLodRange01;
            LodRange01Uu = lodRange01Uu;
            HasLodRange02 = hasLodRange02;
            LodRange02Uu = lodRange02Uu;
        }

        public bool IsEmpty => !HasLodRange01 && !HasLodRange02;
    }

    static Dictionary<string, MeshLod> _byMesh;

    public static bool TryGet(string meshRef, out MeshLod meshLod)
    {
        meshLod = default;
        if (string.IsNullOrEmpty(meshRef))
            return false;
        EnsureLoaded();
        return _byMesh.TryGetValue(meshRef, out meshLod);
    }

    public static void Parse(string text, string source, out Dictionary<string, MeshLod> byMesh)
    {
        byMesh = new Dictionary<string, MeshLod>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(text))
            return;

        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            if (i == 0)
            {
                const string expected = "mesh\tlodRange01\tlodRange02";
                if (line != expected)
                    throw new FormatException(source + ": unexpected header: " + line);
                continue;
            }

            string[] cells = line.Split('\t');
            if (cells.Length != 3)
                throw new FormatException(source + ":" + (i + 1) + " expected 3 columns: " + line);

            string mesh = cells[0].Trim();
            if (mesh.Length == 0)
                throw new FormatException(source + ":" + (i + 1) + " empty mesh ref");

            bool has01 = cells[1].Length > 0;
            bool has02 = cells[2].Length > 0;
            float r01 = 0f;
            float r02 = 0f;
            if (has01)
                r01 = ParseUu(cells[1], source, i + 1, "lodRange01");
            if (has02)
                r02 = ParseUu(cells[2], source, i + 1, "lodRange02");

            if (!has01 && !has02)
                continue;

            var row = new MeshLod(has01, r01, has02, r02);
            if (byMesh.ContainsKey(mesh))
                throw new FormatException(source + ":" + (i + 1) + " duplicate mesh " + mesh);
            byMesh[mesh] = row;
        }
    }

    static float ParseUu(string cell, string source, int line, string column)
    {
        if (!float.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            throw new FormatException(source + ":" + line + " invalid " + column + ": " + cell);
        if (value < 0f)
            Debug.LogError("[StaticMeshLod] " + source + ":" + line + " negative " + column + ": " + value);
        return value;
    }

    static void EnsureLoaded()
    {
        if (_byMesh != null)
            return;

        string path = Path.Combine(Application.streamingAssetsPath, MeshTableRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[StaticMeshLod] mesh LodRange table missing at " + path);
            _byMesh = new Dictionary<string, MeshLod>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        Parse(File.ReadAllText(path), path, out _byMesh);
    }
}