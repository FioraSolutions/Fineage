using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// The two data sources of the original StaticMesh sway, both text under StreamingAssets:
/// <list type="bullet">
/// <item><c>Data/Meta/World/staticmesh-sway-actors.tsv</c>: every map StaticMeshActor whose
/// mesh has <c>UStaticMesh.bSwayObject</c>, with its Location, SwayRotationOrig and the mesh's
/// Frequency / MaxSwayAngle. Derived by <c>scripts/staticmesh_sway_actors.py</c> from the tile
/// t3d/JSON and <c>ue2-staticmesh-sway.tsv</c> (the per-mesh bake from the .usx).</item>
/// <item><c>Data/Meta/World/env-wind.ini</c>: the client's Env.int [WIND] section; only
/// Direction feeds FWind::Sway.</item>
/// </list>
/// Missing or unparseable data is an error naming the file and row, never a default.
/// </summary>
public static class L2StaticMeshSwayData
{
    public const string ActorsRelative = "Data/Meta/World/staticmesh-sway-actors.tsv";
    public const string MeshTableRelative = "Data/Meta/World/ue2-staticmesh-sway.tsv";
    public const string WindRelative = "Data/Meta/World/env-wind.ini";

    public const string StatusSway = "sway";
    public const string StatusMissingMesh = "missing-mesh";

    public sealed class Actor
    {
        public string Tile;
        public string Name;
        public string Mesh;
        public string Package;
        public string Status;
        public Vector3 LocationUu;
        public Vector3Int Rotation;
        public float Frequency;
        public float MaxSwayAngle;
    }

    static Dictionary<string, List<Actor>> _byTile;
    static bool _windLoaded;
    static bool _hasWind;
    static Vector3 _windDirection;

    public static IReadOnlyList<Actor> ForTile(string tile)
    {
        EnsureActors();
        if (_byTile.TryGetValue(tile, out List<Actor> list))
            return list;
        return Array.Empty<Actor>();
    }

    /// <summary>Env.int [WIND] Direction in UE axes. False (and logged) when the file or key is missing.</summary>
    public static bool TryGetWindDirection(out Vector3 ueDirection)
    {
        if (!_windLoaded)
        {
            _windLoaded = true;
            string path = Path.Combine(Application.streamingAssetsPath, WindRelative);
            _hasWind = File.Exists(path)
                ? TryParseWindDirection(File.ReadAllText(path), path, out _windDirection)
                : LogMissing(path);
        }

        ueDirection = _windDirection;
        return _hasWind;
    }

    static bool LogMissing(string path)
    {
        Debug.LogError("[StaticMeshSway] Env.int wind data missing at " + path + "; no StaticMesh sways");
        return false;
    }

    /// <summary>Reads Direction=(X=..,Y=..[,Z=..]) from the [WIND] section of an Env.int text.</summary>
    public static bool TryParseWindDirection(string text, string source, out Vector3 ueDirection)
    {
        ueDirection = Vector3.zero;
        bool inWind = false;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == ';')
                continue;
            if (line[0] == '[')
            {
                inWind = string.Equals(line, "[WIND]", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inWind || !line.StartsWith("Direction=", StringComparison.OrdinalIgnoreCase))
                continue;

            string body = line.Substring("Direction=".Length).Trim().TrimStart('(').TrimEnd(')');
            bool any = false;
            foreach (string part in body.Split(','))
            {
                string[] kv = part.Split('=');
                if (kv.Length != 2 || !float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                {
                    Debug.LogError("[StaticMeshSway] " + source + ":" + (i + 1) + " unparseable wind Direction: " + line);
                    return false;
                }
                switch (kv[0].Trim().ToUpperInvariant())
                {
                    case "X": ueDirection.x = v; any = true; break;
                    case "Y": ueDirection.y = v; any = true; break;
                    case "Z": ueDirection.z = v; any = true; break;
                    default:
                        Debug.LogError("[StaticMeshSway] " + source + ":" + (i + 1) + " unknown Direction axis " + kv[0]);
                        return false;
                }
            }
            if (!any || ueDirection.sqrMagnitude <= 0f)
            {
                Debug.LogError("[StaticMeshSway] " + source + ":" + (i + 1) + " wind Direction is zero: " + line);
                return false;
            }
            return true;
        }

        Debug.LogError("[StaticMeshSway] " + source + " has no [WIND] Direction");
        return false;
    }

    static void EnsureActors()
    {
        if (_byTile != null)
            return;
        _byTile = new Dictionary<string, List<Actor>>(StringComparer.OrdinalIgnoreCase);
        string path = Path.Combine(Application.streamingAssetsPath, ActorsRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[StaticMeshSway] actor index missing at " + path + "; no StaticMesh sways");
            return;
        }
        ParseActors(File.ReadAllLines(path), path, _byTile);
    }

    public static void ParseActors(string[] lines, string source, Dictionary<string, List<Actor>> into)
    {
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
                continue;
            string[] c = line.Split('\t');
            if (c.Length != 13)
            {
                Debug.LogError("[StaticMeshSway] " + source + ":" + (i + 1) + " expected 13 columns, got " + c.Length);
                continue;
            }
            var a = new Actor
            {
                Tile = c[0],
                Name = c[1],
                Mesh = c[2],
                Package = c[3],
                Status = c[4],
            };
            bool ok = TryF(c[5], out float x) & TryF(c[6], out float y) & TryF(c[7], out float z)
                & int.TryParse(c[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out int p)
                & int.TryParse(c[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out int yw)
                & int.TryParse(c[10], NumberStyles.Integer, CultureInfo.InvariantCulture, out int r);
            if (a.Status == StatusMissingMesh)
            {
                throw new InvalidDataException("[StaticMeshSway] " + source + ":" + (i + 1)
                    + " missing-mesh row for tile " + a.Tile + " actor " + a.Name + " mesh " + a.Mesh
                    + " (package " + a.Package + "); scripts/staticmesh_sway_actors.py must fail CI before this ships");
            }
            if (a.Status == StatusSway)
                ok &= TryF(c[11], out a.Frequency) & TryF(c[12], out a.MaxSwayAngle) && a.Frequency > 0f;
            else
                ok = false;
            if (!ok)
            {
                Debug.LogError("[StaticMeshSway] " + source + ":" + (i + 1) + " unparseable row for mesh " + a.Mesh
                    + " (package " + a.Package + "): " + line);
                continue;
            }
            a.LocationUu = new Vector3(x, y, z);
            a.Rotation = new Vector3Int(p, yw, r);
            if (!into.TryGetValue(a.Tile, out List<Actor> list))
                into[a.Tile] = list = new List<Actor>();
            list.Add(a);
        }
    }

    static bool TryF(string s, out float v) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}
