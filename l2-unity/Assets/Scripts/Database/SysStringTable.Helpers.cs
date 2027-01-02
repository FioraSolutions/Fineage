using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SysStringTable
{
    /// <summary>Interlude C6 English sysstring table (<c>sysstring-e.dat</c>).</summary>
    public const string InterludeSysStringRelativePath = "Data/Meta/sysstring-e.tsv";

    /// <summary>Same lookup as <see cref="Get"/>; kept for call sites that already name Interlude explicitly.</summary>
    public string GetInterlude(int id) => Get(id);

    private void ReadActions()
    {
        _strings = new Dictionary<int, SysStringData>();
        _loggedMissingIds.Clear();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSysStringRelativePath);
        if (!File.Exists(dataPath))
        {
            Debug.LogError(
                "SysStringTable: missing Interlude sysstring table path=\"" + dataPath + "\"");
            return;
        }

        foreach (string line in File.ReadLines(dataPath))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0 || !int.TryParse(line.Substring(0, tab), out int id))
                continue;
            string text = line.Substring(tab + 1);
            _strings.TryAdd(id, new SysStringData { Id = id, Name = DatUtils.CleanupString(text) });
        }

        LocalizedMetaTableMerge.ApplySysStringOverlay(
            _strings,
            InterludeSysStringRelativePath,
            LocalizedTablePathResolver.ActiveLocaleTag());
    }

    string ResolveMissing(int id)
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSysStringRelativePath);
        if (_loggedMissingIds.Add(id))
        {
            Debug.LogError(
                "SysStringTable: missing sysstring id="
                + id
                + " in table path=\""
                + dataPath
                + "\"");
        }

        return "[text " + id + "]";
    }
}