using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class SkillNameTable
{
    /// <summary>Interlude C6 English skill name table (<c>skillname-e.dat</c>).</summary>
    public const string InterludeSkillNameRelativePath = "Data/Meta/skillname-e.tsv";

    public void Initialize()
    {
        _loggedMissingKeys.Clear();
        ReadInterludeSkillNames();
    }

    private void ReadInterludeSkillNames()
    {
        _names = new Dictionary<int, Dictionary<int, SkillNameData>>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSkillNameRelativePath);
        if (!File.Exists(dataPath))
        {
            Debug.LogError(
                "SkillNameTable: missing Interlude skillname table path=\"" + dataPath + "\"");
            return;
        }

        _names = LocalizedMetaTableMerge.ParseSkillNamesWithLocale(
            InterludeSkillNameRelativePath,
            File.ReadAllText(dataPath));
    }

    internal static Dictionary<int, Dictionary<int, SkillNameData>> ParseInterludeTsvText(string text)
    {
        var names = new Dictionary<int, Dictionary<int, SkillNameData>>();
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
            if (cells.Length <= IndexDescription)
                continue;
            if (!int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                || !int.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                continue;

            var row = new SkillNameData
            {
                Id = id,
                Level = level,
                Name = DatUtils.CleanupString(cells[IndexName]),
                Desc = DatUtils.CleanupString(cells[IndexDescription]),
            };
            TryAddTo(names, row);
        }

        return names;
    }

    static void TryAddTo(Dictionary<int, Dictionary<int, SkillNameData>> names, SkillNameData row)
    {
        if (!names.TryGetValue(row.Id, out Dictionary<int, SkillNameData> byLevel))
        {
            byLevel = new Dictionary<int, SkillNameData>();
            names[row.Id] = byLevel;
        }

        byLevel.TryAdd(row.Level, row);
    }
}