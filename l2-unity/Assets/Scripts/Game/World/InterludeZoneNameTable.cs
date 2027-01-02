using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Interlude <c>zonename-e.dat</c> (exported as <c>zonename-e.tsv</c>): world-grid tile → zone title shown by
/// <c>ZoneTitleWnd</c> (event 2420). Tile index matches the client map grid: <c>(x &gt;&gt; 15) + 20</c>, <c>(y &gt;&gt; 15) + 18</c>.
/// </summary>
public sealed class InterludeZoneNameTable
{
    public const string RelativePath = "Data/Meta/zonename-e.tsv";

    public sealed class Row
    {
        public int Id;
        public int ColorId;
        public int GridX;
        public int GridY;
        public float TopZ;
        public float BottomZ;
        public string Name;
        public string Map;

        public bool CoversZ(float z) => z <= Math.Max(TopZ, BottomZ) && z >= Math.Min(TopZ, BottomZ);
        public float Height => Math.Abs(TopZ - BottomZ);
    }

    readonly Dictionary<(int X, int Y), List<Row>> _byCell = new Dictionary<(int X, int Y), List<Row>>();
    readonly Dictionary<int, Row> _byId = new Dictionary<int, Row>();

    public int Count => _byId.Count;

    static InterludeZoneNameTable _shared;
    static bool _sharedLoaded;

    /// <summary>Runtime table from StreamingAssets; logs an error and returns null when the file is missing or broken.</summary>
    public static InterludeZoneNameTable Shared
    {
        get
        {
            if (_sharedLoaded)
                return _shared;
            _sharedLoaded = true;
            string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
            if (!File.Exists(path))
            {
                Debug.LogError("[ZoneTitle] missing Interlude zone-name table path=\"" + path + "\" — zone titles will not be shown.");
                return null;
            }

            var errors = new List<string>();
            InterludeZoneNameTable table = Parse(File.ReadAllText(path), errors);
            foreach (string e in errors)
                Debug.LogError("[ZoneTitle] " + RelativePath + ": " + e);
            if (table.Count == 0)
            {
                Debug.LogError("[ZoneTitle] Interlude zone-name table is empty path=\"" + path + "\"");
                return null;
            }

            LocalizedMetaTableMerge.ApplyZoneNameOverlay(table, RelativePath);
            _shared = table;
            return _shared;
        }
    }

    /// <summary>Clears the cached shared table so the next <see cref="Shared"/> load uses the active locale.</summary>
    public static void ReloadForLocaleChange()
    {
        _sharedLoaded = false;
        _shared = null;
    }

    internal bool TryOverrideZoneDisplayName(int id, string name)
    {
        if (string.IsNullOrEmpty(name) || !_byId.TryGetValue(id, out Row row) || row == null)
            return false;
        row.Name = name;
        return true;
    }

    public static InterludeZoneNameTable Parse(string tsv, List<string> errors)
    {
        var table = new InterludeZoneNameTable();
        if (string.IsNullOrEmpty(tsv))
        {
            errors.Add("empty zonename table");
            return table;
        }

        string[] lines = tsv.Split('\n');
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0)
                continue;
            string[] c = line.Split('\t');
            if (c.Length < 7
                || !int.TryParse(c[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                || !int.TryParse(c[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int color)
                || !int.TryParse(c[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int gx)
                || !int.TryParse(c[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int gy)
                || !float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float top)
                || !float.TryParse(c[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float bottom))
            {
                errors.Add("bad row line=" + (i + 1) + " text=\"" + line + "\"");
                continue;
            }

            string name = c[6].Trim();
            if (name.Length == 0)
            {
                errors.Add("empty zone_name id=" + id + " line=" + (i + 1));
                continue;
            }

            var row = new Row
            {
                Id = id,
                ColorId = color,
                GridX = gx,
                GridY = gy,
                TopZ = top,
                BottomZ = bottom,
                Name = name,
                Map = c.Length > 9 ? c[9].Trim() : "",
            };
            table._byId[id] = row;
            if (gx == 0 && gy == 0)
                continue; // territory rows (no tile) — not tile-addressable

            if (!table._byCell.TryGetValue((gx, gy), out List<Row> list))
            {
                list = new List<Row>();
                table._byCell[(gx, gy)] = list;
            }

            list.Add(row);
        }

        return table;
    }

    public bool TryGetById(int id, out Row row) => _byId.TryGetValue(id, out row);

    public static void CellFromL2(float l2X, float l2Y, out int gridX, out int gridY)
    {
        gridX = ((int)Math.Floor(l2X) >> 15) + 20;
        gridY = ((int)Math.Floor(l2Y) >> 15) + 18;
    }

    /// <summary>
    /// Zone title for a world tile and height. Among rows of the tile that cover <paramref name="z"/>:
    /// narrowest height band first (underground zones such as The Ant Nest), then the town row
    /// (has a detailed map), then the highest zone colour, then the lowest id.
    /// </summary>
    public bool TryResolve(int gridX, int gridY, float z, out Row row)
    {
        row = null;
        if (!_byCell.TryGetValue((gridX, gridY), out List<Row> list))
            return false;
        foreach (Row r in list)
        {
            if (!r.CoversZ(z))
                continue;
            if (row == null || Better(r, row))
                row = r;
        }

        return row != null;
    }

    public bool TryResolveL2(float l2X, float l2Y, float l2Z, out Row row)
    {
        CellFromL2(l2X, l2Y, out int gx, out int gy);
        return TryResolve(gx, gy, l2Z, out row);
    }

    static bool Better(Row a, Row b)
    {
        if (Math.Abs(a.Height - b.Height) > 0.5f)
            return a.Height < b.Height;
        bool aTown = a.Map.Length > 0;
        bool bTown = b.Map.Length > 0;
        if (aTown != bTown)
            return aTown;
        if (a.ColorId != b.ColorId)
            return a.ColorId > b.ColorId;
        return a.Id < b.Id;
    }
}
