using System;
using System.Collections.Generic;
using System.IO;
using System.Collections;
using UnityEngine;

public partial class SysStringTable
{
    public const string InterludeSysStringRelativePath = "Data/Meta/sysstring-e.tsv";

    /// <summary>
    /// Interlude sysstring-e.dat rows. SysString_Classic-eu.txt is a later chronicle and renames many ids
    /// (860 "Location" → "Tracking", 898 "Complete" → "Done", 1337 "Confirm" → "OK"), so Interlude windows read these.
    /// </summary>
    private Dictionary<int, string> _interludeStrings;

    /// <summary>Interlude sysstring text; empty when the id is missing.</summary>
    public string GetInterlude(int id)
    {
        if (_interludeStrings == null)
            return "";
        return _interludeStrings.TryGetValue(id, out string s) ? s : "";
    }

    private void ReadInterlude()
    {
        _interludeStrings = new Dictionary<int, string>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSysStringRelativePath);
        if (!File.Exists(dataPath))
        {
            Debug.LogError("SysStringTable: missing Interlude sysstring table path=\"" + dataPath + "\"");
            return;
        }

        foreach (string line in File.ReadLines(dataPath))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0 || !int.TryParse(line.Substring(0, tab), out int id))
                continue;
            _interludeStrings.TryAdd(id, line.Substring(tab + 1));
        }
    }

    private void ReadActions()
    {
        ReadInterlude();
        _strings = new Dictionary<int, SysStringData>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/SysString_Classic-eu.txt");
        if (!File.Exists(dataPath))
        {
            // Debug.LogWarning("File not found: " + dataPath);
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                SysStringData sysData = new SysStringData();

                string[] keyvals = line.Split('\t');

                for (int i = 0; i < keyvals.Length; i++)
                {
                    if (!keyvals[i].Contains("="))
                    {
                        continue;
                    }

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];

                    switch (key)
                    {
                        case "stringID":
                            sysData.Id = int.Parse(value);
                            break;
                        case "string":
                            sysData.Name = DatUtils.CleanupString(value);
                            break;
                    }
                }

                if (_strings.ContainsKey(sysData.Id) != true)
                {
                    _strings.TryAdd(sysData.Id, sysData);
                }
            }

            // Debug.Log($"Successfully imported {_strings.Count} SysString_Classic(s)");
        }

    }
}
