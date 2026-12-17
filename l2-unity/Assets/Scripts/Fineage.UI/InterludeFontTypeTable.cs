using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Interlude TextBox <c>fontType</c> → Unity Font Resources path (lossless xdat extract).
/// </summary>
public static class InterludeFontTypeTable
{
    public const string RelativePath = "Data/Meta/UI/interlude-font-types.tsv";

    public static Func<string> TextOverride;

    static readonly Dictionary<int, string> ByType = new Dictionary<int, string>();
    static bool _loaded;

    public static string FormatMissingTableError(string path) =>
        "InterludeFontTypeTable: missing table path=\"" + path + "\"";

    public static string FormatMissingFontTypeError(int fontType) =>
        "InterludeFontTypeTable: fontType " + fontType + " has no Resources font path";

    public static void ClearForTests()
    {
        ByType.Clear();
        _loaded = false;
        TextOverride = null;
    }

    public static void Load()
    {
        if (_loaded)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        string text = TextOverride != null ? TextOverride() : (File.Exists(path) ? File.ReadAllText(path) : null);
        LoadFrom(text, path);
    }

    public static void LoadFrom(string text, string pathForErrors)
    {
        ByType.Clear();
        _loaded = true;
        if (string.IsNullOrEmpty(text))
        {
            Debug.LogError(FormatMissingTableError(pathForErrors));
            return;
        }

        using (var reader = new StringReader(text))
        {
            string header = reader.ReadLine();
            if (header == null)
            {
                Debug.LogError(FormatMissingTableError(pathForErrors));
                return;
            }

            string line;
            int lineNo = 1;
            while ((line = reader.ReadLine()) != null)
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 2 || !int.TryParse(cols[0], out int fontType) || string.IsNullOrEmpty(cols[1]))
                {
                    Debug.LogError(
                        "InterludeFontTypeTable: parse error path=\"" + pathForErrors + "\" line=" + lineNo);
                    continue;
                }

                ByType[fontType] = cols[1];
            }
        }
    }

    public static bool TryGetResourcesFontPath(int fontType, out string resourcesPath)
    {
        Load();
        resourcesPath = null;
        if (fontType == -9999)
            return false;
        return ByType.TryGetValue(fontType, out resourcesPath) && !string.IsNullOrEmpty(resourcesPath);
    }
}