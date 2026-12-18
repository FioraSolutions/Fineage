using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Per-mesh <c>UStaticMesh.bUseBillBoard</c> from the client's StaticMeshes/*.usx, baked as text into
/// <c>Data/Meta/World/ue2-staticmesh-billboard.tsv</c> (mesh, package, bUseBillBoard). Only meshes with
/// the flag set are listed. In Interlude the only placed billboard mesh is
/// <c>FX_E_S.Flameset.Default_Flame01</c> (braziers, fire pots, torches); the other rows are tree LOD
/// billboards that no committed map places.
/// A missing or unparseable table is an error naming the file, never a silent default.
/// </summary>
public static class L2StaticMeshBillboardData
{
    public const string MeshTableRelative = "Data/Meta/World/ue2-staticmesh-billboard.tsv";

    static HashSet<string> _meshes;

    /// <summary>True when the UE2 mesh ref (<c>Package.Group.Mesh</c>, any case) has bUseBillBoard.</summary>
    public static bool IsBillboardMesh(string meshRef)
    {
        if (string.IsNullOrEmpty(meshRef))
            return false;
        EnsureLoaded();
        return _meshes.Contains(meshRef);
    }

    public static int Count
    {
        get
        {
            EnsureLoaded();
            return _meshes.Count;
        }
    }

    /// <summary>Parses the table text. Throws <see cref="FormatException"/> on a malformed row.</summary>
    public static HashSet<string> Parse(string text, string source)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] lines = (text ?? "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            if (i == 0 && line.StartsWith("mesh\t", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length != 3 || (cols[2] != "0" && cols[2] != "1"))
                throw new FormatException(source + ":" + (i + 1) + ": expected mesh<TAB>package<TAB>bUseBillBoard, got '" + line + "'");
            if (cols[2] == "1")
                set.Add(cols[0].Trim());
        }
        return set;
    }

    static void EnsureLoaded()
    {
        if (_meshes != null)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, MeshTableRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[StaticMeshBillboard] table missing at " + path + "; no StaticMesh billboards");
            _meshes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return;
        }
        _meshes = Parse(File.ReadAllText(path), path);
    }
}
