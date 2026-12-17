using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// UKX AnimNotify_Sound import bindings: (package, notify, stem) → official wave group.
/// Disambiguates shared monster stems such as <c>h_silenos_wait_alt_2</c>.
/// </summary>
public static class OfficialUkxSoundImports
{
    public const string RelativePath = "Data/Meta/Sounds/official-ukx-sound-imports.tsv";

    public static Func<string> TextOverride;

    sealed class ImportRow
    {
        public string WavePackage;
        public string WaveGroup;
    }

    static readonly Dictionary<string, ImportRow> ByKey =
        new Dictionary<string, ImportRow>(StringComparer.OrdinalIgnoreCase);
    static bool _loaded;

    public static string FormatMissingTableError(string path) =>
        "OfficialUkxSoundImports: missing table path=\"" + path + "\"";

    public static string FormatMissingBindingError(string ukxPackage, string notifyName, string soundStem) =>
        "OfficialUkxSoundImports: missing import binding ukx_package=\"" + (ukxPackage ?? "")
        + "\" notify=\"" + (notifyName ?? "") + "\" sound_stem=\"" + (soundStem ?? "") + "\"";

    public static void ClearForTests()
    {
        ByKey.Clear();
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
        ByKey.Clear();
        _loaded = true;
        if (string.IsNullOrEmpty(text))
        {
            Debug.LogError(FormatMissingTableError(pathForErrors));
            return;
        }

        int lineNo = 0;
        using (var reader = new StringReader(text))
        {
            string header = reader.ReadLine();
            lineNo++;
            if (header == null)
            {
                Debug.LogError(FormatMissingTableError(pathForErrors));
                return;
            }

            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 5)
                {
                    Debug.LogError(
                        "OfficialUkxSoundImports: parse error path=\"" + pathForErrors + "\" line=" + lineNo);
                    continue;
                }

                string key = Key(cols[0], cols[1], cols[2]);
                string wavePackage = cols[3];
                string group = cols[4];
                if (string.IsNullOrEmpty(group))
                {
                    Debug.LogError(
                        "OfficialUkxSoundImports: empty wave_group path=\"" + pathForErrors + "\" line=" + lineNo);
                    continue;
                }

                ByKey[key] = new ImportRow
                {
                    WavePackage = wavePackage ?? string.Empty,
                    WaveGroup = group
                };
            }
        }
    }

    public static bool TryGetWaveGroup(
        string ukxPackage,
        string notifyName,
        string soundStem,
        out string waveGroup)
    {
        waveGroup = null;
        return TryGetImport(ukxPackage, notifyName, soundStem, out _, out waveGroup);
    }

    public static bool TryGetImport(
        string ukxPackage,
        string notifyName,
        string soundStem,
        out string wavePackage,
        out string waveGroup)
    {
        Load();
        wavePackage = null;
        waveGroup = null;
        if (string.IsNullOrEmpty(ukxPackage) || string.IsNullOrEmpty(notifyName) || string.IsNullOrEmpty(soundStem))
            return false;
        if (!ByKey.TryGetValue(Key(ukxPackage, notifyName, soundStem), out ImportRow row) || row == null)
            return false;
        wavePackage = row.WavePackage;
        waveGroup = row.WaveGroup;
        return !string.IsNullOrEmpty(waveGroup);
    }

    static string Key(string ukxPackage, string notifyName, string soundStem) =>
        ukxPackage + "\0" + notifyName + "\0" + soundStem;
}