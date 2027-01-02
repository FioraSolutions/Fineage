using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>Merges sparse locale overlays into English meta table rows (per-id override).</summary>
public static class LocalizedMetaTableMerge
{
    public static void ApplySysStringOverlay(
        Dictionary<int, SysStringData> table,
        string englishRelativePath,
        string localeTag)
    {
        if (table == null)
            return;
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(englishRelativePath, localeTag);
        if (overlayPath == null)
            return;

        foreach (string line in File.ReadLines(overlayPath))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0 || !int.TryParse(line.Substring(0, tab), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                continue;
            string text = DatUtils.CleanupString(line.Substring(tab + 1));
            if (!table.TryGetValue(id, out SysStringData row) || row == null)
            {
                table[id] = new SysStringData { Id = id, Name = text };
                continue;
            }

            row.Name = text;
        }
    }

    public static void ApplySystemMessageOverlay(
        Dictionary<int, SystemMessageDat> table,
        string englishRelativePath,
        string localeTag)
    {
        if (table == null)
            return;
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(englishRelativePath, localeTag);
        if (overlayPath == null)
            return;

        foreach (string line in File.ReadLines(overlayPath))
            MergeSystemMessageLine(table, line);
    }

    static void MergeSystemMessageLine(Dictionary<int, SystemMessageDat> table, string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;
        string[] cells = line.Split('\t');
        if (cells.Length < 2
            || !int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
            return;

        string message = cells[1];
        if (!table.TryGetValue(id, out SystemMessageDat row) || row == null)
        {
            table[id] = new SystemMessageDat
            {
                Id = id,
                Message = message,
                OriginalMessage = message,
            };
            return;
        }

        row.Message = message;
        row.OriginalMessage = message;
    }

    public static Dictionary<int, NpcName> ParseNpcNamesWithLocale(string englishRelativePath, string englishText)
    {
        var names = NpcNameTable.ParseInterludeTsvText(englishText);
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(
            englishRelativePath,
            LocalizedTablePathResolver.ActiveLocaleTag());
        if (overlayPath == null)
            return names;

        var overlay = NpcNameTable.ParseInterludeTsvText(File.ReadAllText(overlayPath));
        foreach (KeyValuePair<int, NpcName> pair in overlay)
        {
            if (pair.Value == null)
                continue;
            if (!names.TryGetValue(pair.Key, out NpcName target) || target == null)
            {
                names[pair.Key] = pair.Value;
                continue;
            }

            if (!string.IsNullOrEmpty(pair.Value.Name))
                target.Name = pair.Value.Name;
            if (!string.IsNullOrEmpty(pair.Value.Title))
                target.Title = pair.Value.Title;
            if (!string.IsNullOrEmpty(pair.Value.TitleColor))
                target.TitleColor = pair.Value.TitleColor;
        }

        return names;
    }

    public static Dictionary<int, Dictionary<int, SkillNameData>> ParseSkillNamesWithLocale(
        string englishRelativePath,
        string englishText)
    {
        var names = SkillNameTable.ParseInterludeTsvText(englishText);
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(
            englishRelativePath,
            LocalizedTablePathResolver.ActiveLocaleTag());
        if (overlayPath == null)
            return names;

        var overlay = SkillNameTable.ParseInterludeTsvText(File.ReadAllText(overlayPath));
        foreach (KeyValuePair<int, Dictionary<int, SkillNameData>> skill in overlay)
        {
            if (skill.Value == null)
                continue;
            if (!names.TryGetValue(skill.Key, out Dictionary<int, SkillNameData> byLevel) || byLevel == null)
            {
                names[skill.Key] = skill.Value;
                continue;
            }

            foreach (KeyValuePair<int, SkillNameData> levelRow in skill.Value)
            {
                if (levelRow.Value == null)
                    continue;
                if (!byLevel.TryGetValue(levelRow.Key, out SkillNameData target) || target == null)
                {
                    byLevel[levelRow.Key] = levelRow.Value;
                    continue;
                }

                if (!string.IsNullOrEmpty(levelRow.Value.Name))
                    target.Name = levelRow.Value.Name;
                if (!string.IsNullOrEmpty(levelRow.Value.Desc))
                    target.Desc = levelRow.Value.Desc;
            }
        }

        return names;
    }

    public static void ApplyItemNameOverlay(Dictionary<int, ItemName> table, string englishRelativePath)
    {
        if (table == null)
            return;
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(
            englishRelativePath,
            LocalizedTablePathResolver.ActiveLocaleTag());
        if (overlayPath == null)
            return;

        foreach (string line in File.ReadLines(overlayPath))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 2
                || !int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                continue;

            if (!table.TryGetValue(id, out ItemName entry) || entry == null)
            {
                entry = new ItemName { Id = id };
                table[id] = entry;
            }

            if (cells.Length > 1 && !string.IsNullOrEmpty(cells[1]))
                entry.Name = cells[1];
            if (cells.Length > 2)
                entry.AdditionalName = (cells[2] ?? string.Empty).Trim();
            if (cells.Length > 3 && !string.IsNullOrEmpty(cells[3]))
                entry.Description = DatUtils.CleanupStringOldData(cells[3]);
        }
    }

    public static void ApplyZoneNameOverlay(InterludeZoneNameTable table, string englishRelativePath)
    {
        if (table == null)
            return;

        string localeTag = LocalizedTablePathResolver.ActiveLocaleTag();
        string overlayPath = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(
            englishRelativePath,
            localeTag);
        if (overlayPath == null)
            overlayPath = LocalizedTablePathResolver.TryResolveRetailLocaleParallelAbsolute(
                englishRelativePath,
                localeTag);
        if (overlayPath == null)
            return;

        foreach (string line in File.ReadLines(overlayPath))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("nbr\t", StringComparison.Ordinal))
                continue;

            string[] cells = line.Split('\t');
            if (cells.Length < 2
                || !int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                continue;

            string zoneName = cells.Length >= 7
                ? cells[6].Trim()
                : cells.Length > 1
                    ? cells[1].Trim()
                    : string.Empty;

            if (zoneName.Length == 0)
                continue;

            table.TryOverrideZoneDisplayName(id, zoneName);
        }
    }
}