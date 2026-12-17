using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Icon references the shipped Interlude Icon.utx cannot serve, enumerated in
/// <c>l2-unity/docs/interlude-ref/world/icon-exceptions.tsv</c>. Boot does not cache them;
/// <see cref="IconManager.GetIcon"/> fails with <see cref="InterludeDataMissingException"/>.
/// </summary>
public static class ItemIconExceptionTable
{
    public const string RelativePathFromAssets = "../docs/interlude-ref/world/icon-exceptions.tsv";

    static HashSet<string> _references;

    public static HashSet<string> Load()
    {
        if (_references != null)
            return _references;
        _references = new HashSet<string>(StringComparer.Ordinal);
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, RelativePathFromAssets));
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
        if (_references.Count == 0)
            throw new InterludeDataMissingException("itemicon-table", "icon-exceptions.tsv", path, "exception table is empty");
        return _references;
    }

    public static bool IsEnumeratedReference(string iconReference) =>
        !string.IsNullOrEmpty(iconReference) && Load().Contains(iconReference);
}