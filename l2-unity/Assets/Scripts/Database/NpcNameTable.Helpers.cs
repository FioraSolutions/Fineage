using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class NpcNameTable
{
    /// <summary>Interlude C6 English NPC name table (<c>npcname-e.dat</c>).</summary>
    public const string InterludeNpcNameRelativePath = "Data/Meta/npcname-e.tsv";

    private void ReadNpcgrps()
    {
        _loggedMissingIds.Clear();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcNameRelativePath);
        if (!File.Exists(dataPath))
        {
            _npcNames = new Dictionary<int, NpcName>();
            Debug.LogError(
                "NpcNameTable: missing Interlude npcname table path=\"" + dataPath + "\"");
            return;
        }

        _npcNames = LocalizedMetaTableMerge.ParseNpcNamesWithLocale(
            InterludeNpcNameRelativePath,
            File.ReadAllText(dataPath));
    }

    /// <summary>Sync reload when the UI language changes (tables already initialized).</summary>
    public void ReloadForLocaleChange() => ReadNpcgrps();

    internal static Dictionary<int, NpcName> ParseInterludeTsvText(string text)
    {
        var names = new Dictionary<int, NpcName>();
        if (string.IsNullOrEmpty(text))
            return names;

        using var reader = new StringReader(text);
        if (reader.ReadLine() == null)
            return names;

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 2
                || !int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                continue;

            var row = new NpcName
            {
                Id = id,
                Name = DatUtils.CleanupString(cells[1]),
            };
            if (cells.Length > 2)
                row.Title = DatUtils.CleanupString(cells[2]);
            if (cells.Length > 3)
                row.TitleColor = RgbColumnToTitleColor(cells[3]);

            names.TryAdd(id, row);
        }

        return names;
    }

    /// <summary><c>[R,G,B]</c> JSON column → retail <c>RRGGBBFF</c> title color (same order as append script).</summary>
    static string RgbColumnToTitleColor(string rgbCell)
    {
        if (string.IsNullOrEmpty(rgbCell))
            return string.Empty;
        string trimmed = rgbCell.Trim();
        if (trimmed.StartsWith("[", StringComparison.Ordinal))
            trimmed = trimmed.Substring(1);
        if (trimmed.EndsWith("]", StringComparison.Ordinal))
            trimmed = trimmed.Substring(0, trimmed.Length - 1);
        string[] parts = trimmed.Split(',');
        if (parts.Length < 3)
            return string.Empty;
        if (!TryParseByte(parts[0], out byte r)
            || !TryParseByte(parts[1], out byte g)
            || !TryParseByte(parts[2], out byte b))
            return string.Empty;
        return r.ToString("X2", CultureInfo.InvariantCulture)
            + g.ToString("X2", CultureInfo.InvariantCulture)
            + b.ToString("X2", CultureInfo.InvariantCulture)
            + "FF";
    }

    static bool TryParseByte(string text, out byte value)
    {
        return byte.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public NpcName GetNpcName(int id)
    {
        if (_npcNames != null && _npcNames.TryGetValue(id, out NpcName npcName) && npcName != null)
            return npcName;
        return ResolveMissing(id);
    }

    NpcName ResolveMissing(int id)
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcNameRelativePath);
        if (_loggedMissingIds.Add(id))
        {
            Debug.LogError(
                "NpcNameTable: missing npcname id="
                + id
                + " in table path=\""
                + dataPath
                + "\"");
        }

        return new NpcName
        {
            Id = id,
            Name = "[text " + id + "]",
        };
    }
}