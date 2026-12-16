using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Maps a logical <c>Package.Object</c> texture reference to the Resources folder that
/// actually holds the committed PNG (from <c>InterludeTextureExportIndex.tsv</c>).
/// </summary>
public static class L2InterludeTextureExportIndex
{
    const string StreamingRelativePath = "Data/Meta/InterludeTextureExportIndex.tsv";

    static readonly Dictionary<string, List<string>> ByObjectName =
        new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

    static bool _loaded;

    public static void ResetForTests()
    {
        _loaded = false;
        ByObjectName.Clear();
    }

    public static string ResolveStoragePackage(string wantPackage, string leaf)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(wantPackage))
            throw new ArgumentException("want package is empty", nameof(wantPackage));
        if (string.IsNullOrEmpty(leaf))
            throw new ArgumentException("texture leaf is empty", nameof(leaf));

        if (!ByObjectName.TryGetValue(leaf, out List<string> storages) || storages.Count == 0)
            throw new InvalidOperationException(
                "Interlude texture export index has no Texture export named " + leaf
                + " (reference=" + wantPackage + "." + leaf + ")");

        for (int i = 0; i < storages.Count; i++)
        {
            if (string.Equals(storages[i], wantPackage, StringComparison.OrdinalIgnoreCase))
                return storages[i];
        }

        if (storages.Count == 1)
            return storages[0];

        throw new InvalidOperationException(
            "Interlude texture " + wantPackage + "." + leaf + " is ambiguous in the export index; storages: "
            + string.Join(", ", storages));
    }

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        ByObjectName.Clear();

        string path = Path.Combine(Application.streamingAssetsPath, StreamingRelativePath);
        if (!File.Exists(path))
            throw new InvalidOperationException("missing StreamingAssets/" + StreamingRelativePath);

        using var reader = new StreamReader(path);
        string header = reader.ReadLine();
        if (header == null || !header.StartsWith("storage_package", StringComparison.Ordinal))
            throw new InvalidOperationException("invalid " + StreamingRelativePath + " header");

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 2)
                continue;
            string storage = cols[0].Trim();
            string objectName = cols[1].Trim();
            if (storage.Length == 0 || objectName.Length == 0)
                continue;
            if (!ByObjectName.TryGetValue(objectName, out List<string> list))
            {
                list = new List<string>();
                ByObjectName[objectName] = list;
            }
            bool seen = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], storage, StringComparison.OrdinalIgnoreCase))
                {
                    seen = true;
                    break;
                }
            }
            if (!seen)
                list.Add(storage);
        }
    }
}