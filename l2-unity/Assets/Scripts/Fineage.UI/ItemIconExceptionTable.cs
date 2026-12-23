using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Icon references the shipped Interlude Icon.utx cannot serve, listed in
/// <c>StreamingAssets/Data/Meta/icon-exceptions.tsv</c> (generated with
/// <c>tools/interlude-extract/build_icon_index.py</c>). Boot does not cache enumerated
/// names; <see cref="IconManager.GetIcon"/> fails with <see cref="InterludeDataMissingException"/>.
/// An empty table is valid when every Interlude item icon resolves.
/// </summary>
public static class ItemIconExceptionTable
{
    /// <summary>Relative to <see cref="Application.streamingAssetsPath"/>; ships in standalone builds.</summary>
    public const string RelativePath = "Data/Meta/icon-exceptions.tsv";

    static HashSet<string> _references;

    public static HashSet<string> Load()
    {
        if (_references != null)
            return _references;
        _references = new HashSet<string>(StringComparer.Ordinal);
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
            throw new InterludeDataMissingException("itemicon-table", "icon-exceptions.tsv", path, "exception table missing");
        foreach (string line in File.ReadAllLines(path))
        {
            if (line.Length == 0 || line[0] == '#' || line.StartsWith("reference\t", StringComparison.Ordinal))
                continue;
            int tab = line.IndexOf('\t');
            if (tab > 0)
                _references.Add(line.Substring(0, tab));
        }
        return _references;
    }

    public static bool IsEnumeratedReference(string iconReference) =>
        !string.IsNullOrEmpty(iconReference) && Load().Contains(iconReference);
}