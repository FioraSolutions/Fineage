using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class SystemMessageTable
{
    /// <summary>Interlude C6 English system message table (<c>systemmsg-e.dat</c>).</summary>
    public const string InterludeSystemMsgRelativePath = "Data/Meta/systemmsg-e.tsv";

    private void ReadDatFile()
    {
        _systemMessages = new Dictionary<int, SystemMessageDat>();
        _loggedMissingIds.Clear();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSystemMsgRelativePath);
        if (!File.Exists(dataPath))
        {
            Debug.LogError(
                "SystemMessageTable: missing Interlude systemmsg table path=\"" + dataPath + "\"");
            return;
        }

        using var reader = new StreamReader(dataPath);
        string header = reader.ReadLine();
        if (header == null)
        {
            Debug.LogError("SystemMessageTable: empty Interlude systemmsg table path=\"" + dataPath + "\"");
            return;
        }

        string[] cols = header.Split('\t');
        int idIdx = IndexOfColumn(cols, "id");
        int messageIdx = IndexOfColumn(cols, "message");
        int groupIdx = IndexOfColumn(cols, "group");
        int rgbaIdx = IndexOfColumn(cols, "rgba");
        int soundIdx = IndexOfColumn(cols, "item_sound");
        if (idIdx < 0 || messageIdx < 0)
        {
            Debug.LogError(
                "SystemMessageTable: Interlude systemmsg table missing id/message columns path=\""
                + dataPath
                + "\"");
            return;
        }

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length <= idIdx || cells.Length <= messageIdx)
                continue;
            if (!int.TryParse(cells[idIdx], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                continue;

            string message = cells[messageIdx];
            var row = new SystemMessageDat
            {
                Id = id,
                Message = message,
                OriginalMessage = message,
            };
            if (groupIdx >= 0 && groupIdx < cells.Length
                && int.TryParse(cells[groupIdx], NumberStyles.Integer, CultureInfo.InvariantCulture, out int group))
                row.Group = group;
            if (rgbaIdx >= 0 && rgbaIdx < cells.Length)
                row.Color = RgbaColumnToChatColor(cells[rgbaIdx]);
            if (soundIdx >= 0 && soundIdx < cells.Length && !string.IsNullOrEmpty(cells[soundIdx]))
                row.ItemSound = cells[soundIdx];

            _systemMessages.TryAdd(id, row);
        }

        LocalizedMetaTableMerge.ApplySystemMessageOverlay(
            _systemMessages,
            InterludeSystemMsgRelativePath,
            LocalizedTablePathResolver.ActiveLocaleTag());
    }

    static int IndexOfColumn(string[] cols, string name)
    {
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] == name)
                return i;
        }
        return -1;
    }

    /// <summary>Matches legacy Classic import: BGR from RGBA with alpha suffix <c>B0</c>.</summary>
    static string RgbaColumnToChatColor(string rgba)
    {
        if (string.IsNullOrEmpty(rgba))
            return "000000B0";
        string trimmed = rgba.Trim();
        if (trimmed.StartsWith("[", StringComparison.Ordinal))
            trimmed = trimmed.Substring(1);
        if (trimmed.EndsWith("]", StringComparison.Ordinal))
            trimmed = trimmed.Substring(0, trimmed.Length - 1);
        string[] parts = trimmed.Split(',');
        if (parts.Length < 3)
            return "000000B0";
        if (!TryParseByte(parts[0], out byte r)
            || !TryParseByte(parts[1], out byte g)
            || !TryParseByte(parts[2], out byte b))
            return "000000B0";
        return b.ToString("X2", CultureInfo.InvariantCulture)
            + g.ToString("X2", CultureInfo.InvariantCulture)
            + r.ToString("X2", CultureInfo.InvariantCulture)
            + "B0";
    }

    static bool TryParseByte(string text, out byte value)
    {
        return byte.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public SystemMessageDat GetSystemMessage(int id)
    {
        if (_systemMessages != null
            && _systemMessages.TryGetValue(id, out SystemMessageDat message)
            && message != null)
            return message;
        return ResolveMissing(id);
    }

    SystemMessageDat ResolveMissing(int id)
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSystemMsgRelativePath);
        if (_loggedMissingIds.Add(id))
        {
            Debug.LogError(
                "SystemMessageTable: missing systemmsg id="
                + id
                + " in table path=\""
                + dataPath
                + "\"");
        }

        string placeholder = "[text " + id + "]";
        return new SystemMessageDat
        {
            Id = id,
            Message = placeholder,
            OriginalMessage = placeholder,
        };
    }
}