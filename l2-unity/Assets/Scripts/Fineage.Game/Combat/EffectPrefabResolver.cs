using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Picks the Interlude-backed Resources path when multiple effect prefabs share a stem.
/// Logic matches tools/interlude-extract/effect_prefab_resolver.py (manifest + placement + .uc refs).
/// </summary>
public static class EffectPrefabResolver
{
    static readonly Regex ReferenceRe = new Regex(
        @"Reference:\s*\w+'lineageeffect\.([^']+)'",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static readonly Regex FolderVidRe = new Regex(@"_v(\d+)(?:_|$)", RegexOptions.Compiled);

    static Dictionary<string, HashSet<string>> _manifestFolders;
    static Dictionary<string, HashSet<string>> _placementFolders;
    static Dictionary<string, string> _canonicalOverrides;

    public static string ChoosePrefabResourcePath(string assetKey, IList<string> resourcePaths)
    {
        string key = (assetKey ?? string.Empty).Trim().ToLowerInvariant();
        var paths = new List<string>();
        if (resourcePaths != null)
        {
            for (int i = 0; i < resourcePaths.Count; i++)
            {
                string path = resourcePaths[i];
                if (string.IsNullOrEmpty(path) || paths.Contains(path))
                    continue;
                paths.Add(path.Trim());
            }
        }

        paths.Sort(StringComparer.Ordinal);

        if (paths.Count == 0)
            throw new InvalidOperationException("effect prefab " + key + ": no candidate paths");
        if (paths.Count == 1)
            return paths[0];

        string overridePath;
        if (TryCanonicalOverride(key, out overridePath))
        {
            if (!paths.Contains(overridePath))
                throw new InvalidOperationException(
                    "effect prefab " + key + ": canonical override not in scanned prefabs: " + overridePath);
            return overridePath;
        }

        var interlude = new List<KeyValuePair<string, HashSet<string>>>();
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            string ucText;
            if (!TryReadInterludeUc(path, out ucText))
                continue;
            interlude.Add(new KeyValuePair<string, HashSet<string>>(path, LineageEffectRefs(ucText)));
        }

        if (interlude.Count == 0)
            throw new InvalidOperationException(
                "effect prefab " + key + ": no Interlude .uc among " + paths.Count + " duplicates");

        var pool = new List<string>();
        for (int i = 0; i < interlude.Count; i++)
        {
            if (IsPrimaryInterludeClass(key, interlude[i].Value))
                pool.Add(interlude[i].Key);
        }

        if (pool.Count == 0)
        {
            for (int i = 0; i < interlude.Count; i++)
                pool.Add(interlude[i].Key);
        }

        var preferred = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> manifest;
        if (ManifestFolders().TryGetValue(key, out manifest))
            preferred.UnionWith(manifest);
        HashSet<string> placement;
        if (PlacementFolders().TryGetValue(key, out placement))
            preferred.UnionWith(placement);

        if (preferred.Count > 0)
        {
            var narrowed = new List<string>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (preferred.Contains(FolderNameFromResourcesPath(pool[i])))
                    narrowed.Add(pool[i]);
            }

            if (narrowed.Count > 0)
                pool = narrowed;
        }

        pool.Sort(ComparePoolPaths);

        int lowestVid = FolderVisualId(FolderNameFromResourcesPath(pool[0]));
        var sameVid = new List<string>();
        for (int i = 0; i < pool.Count; i++)
        {
            if (FolderVisualId(FolderNameFromResourcesPath(pool[i])) == lowestVid)
                sameVid.Add(pool[i]);
        }

        if (sameVid.Count == 1)
            return sameVid[0];

        throw new InvalidOperationException(
            "effect prefab " + key + ": ambiguous after Interlude filters (" + sameVid.Count +
            " tied at visual id " + lowestVid.ToString(CultureInfo.InvariantCulture) + ")");
    }

    static int ComparePoolPaths(string a, string b)
    {
        int idA = FolderVisualId(FolderNameFromResourcesPath(a));
        int idB = FolderVisualId(FolderNameFromResourcesPath(b));
        int cmp = idA.CompareTo(idB);
        if (cmp != 0)
            return cmp;
        cmp = a.Length.CompareTo(b.Length);
        return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
    }

    static int ComparePathLengthThenOrdinal(string a, string b)
    {
        int cmp = a.Length.CompareTo(b.Length);
        return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
    }

    static bool TryCanonicalOverride(string assetKey, out string resourcesPath)
    {
        resourcesPath = null;
        return CanonicalOverrides().TryGetValue(assetKey, out resourcesPath);
    }

    static Dictionary<string, string> CanonicalOverrides()
    {
        if (_canonicalOverrides != null)
            return _canonicalOverrides;

        _canonicalOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string docs = DocsInterludeRefRoot();
        string path = Path.Combine(docs, "skills", "effect-prefab-canonical.tsv");
        if (!File.Exists(path))
            return _canonicalOverrides;

        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0)
            return _canonicalOverrides;

        string[] header = lines[0].Split('\t');
        int keyIdx = Array.IndexOf(header, "asset_key");
        int pathIdx = Array.IndexOf(header, "resources_path");
        if (keyIdx < 0 || pathIdx < 0)
            return _canonicalOverrides;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] fields = line.Split('\t');
            if (fields.Length <= Math.Max(keyIdx, pathIdx))
                continue;
            string key = fields[keyIdx].Trim().ToLowerInvariant();
            string value = fields[pathIdx].Trim();
            if (key.Length > 0 && value.Length > 0)
                _canonicalOverrides[key] = value;
        }

        return _canonicalOverrides;
    }

    static Dictionary<string, HashSet<string>> ManifestFolders()
    {
        if (_manifestFolders != null)
            return _manifestFolders;

        _manifestFolders = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        string manifestPath = Path.Combine(
            Application.dataPath,
            "Editor",
            "L2EffectGenerator",
            "Data",
            "interlude_vfx_manifest.json");
        if (!File.Exists(manifestPath))
            return _manifestFolders;

        string json = File.ReadAllText(manifestPath);
        InterludeVfxManifest manifest = JsonUtility.FromJson<InterludeVfxManifest>(json);
        if (manifest == null || manifest.entries == null)
            return _manifestFolders;

        for (int i = 0; i < manifest.entries.Length; i++)
        {
            InterludeVfxEntry entry = manifest.entries[i];
            if (entry == null || string.IsNullOrEmpty(entry.folderName) || entry.effectClasses == null)
                continue;
            string folder = entry.folderName.Trim().ToLowerInvariant();
            for (int j = 0; j < entry.effectClasses.Length; j++)
            {
                string cls = entry.effectClasses[j];
                if (string.IsNullOrEmpty(cls))
                    continue;
                string lowered = cls.ToLowerInvariant();
                HashSet<string> set;
                if (!_manifestFolders.TryGetValue(lowered, out set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    _manifestFolders[lowered] = set;
                }

                set.Add(folder);
            }
        }

        return _manifestFolders;
    }

    static Dictionary<string, HashSet<string>> PlacementFolders()
    {
        if (_placementFolders != null)
            return _placementFolders;

        _placementFolders = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        string placementPath = Path.Combine(DocsInterludeRefRoot(), "skills", "skill-effect-placement.tsv");
        if (!File.Exists(placementPath))
            return _placementFolders;

        string effectsRoot = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        string[] lines = File.ReadAllLines(placementPath);
        if (lines.Length == 0)
            return _placementFolders;

        string[] header = lines[0].Split('\t');
        int visualIdx = Array.IndexOf(header, "visual_key");
        int effectIdx = Array.IndexOf(header, "effect_class");
        if (visualIdx < 0 || effectIdx < 0)
            return _placementFolders;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] fields = line.Split('\t');
            if (fields.Length <= Math.Max(visualIdx, effectIdx))
                continue;

            string visualKey = fields[visualIdx].Trim().ToLowerInvariant();
            string effectClass = fields[effectIdx].Trim().ToLowerInvariant();
            if (visualKey.Length == 0 || effectClass.Length == 0)
                continue;

            string visualId = visualKey.Substring(visualKey.LastIndexOf('.') + 1);
            string stem = EffectStem(effectClass);
            string folderA = stem + "_v" + visualId;
            string folderB = "viz_" + visualId;
            TryAddPlacementFolder(effectClass, effectsRoot, folderA);
            TryAddPlacementFolder(effectClass, effectsRoot, folderB);
        }

        return _placementFolders;
    }

    static void TryAddPlacementFolder(string effectClass, string effectsRoot, string folderName)
    {
        if (!Directory.Exists(Path.Combine(effectsRoot, folderName)))
            return;

        HashSet<string> set;
        if (!_placementFolders.TryGetValue(effectClass, out set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _placementFolders[effectClass] = set;
        }

        set.Add(folderName.ToLowerInvariant());
    }

    static string DocsInterludeRefRoot()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref"));
    }

    static string EffectStem(string effectClass)
    {
        string lowered = effectClass.ToLowerInvariant();
        string[] suffixes = { "_ca", "_ta", "_fl", "_cs", "_ra", "_pr", "_fo" };
        for (int i = 0; i < suffixes.Length; i++)
        {
            if (lowered.EndsWith(suffixes[i], StringComparison.Ordinal))
                return lowered.Substring(0, lowered.Length - suffixes[i].Length);
        }

        return lowered;
    }

    static string FolderNameFromResourcesPath(string resourcesPath)
    {
        string[] parts = resourcesPath.Replace('\\', '/').Split('/');
        return parts.Length > 2 ? parts[2].ToLowerInvariant() : string.Empty;
    }

    static int FolderVisualId(string folderName)
    {
        if (string.IsNullOrEmpty(folderName))
            return int.MaxValue;

        string lowered = folderName.ToLowerInvariant();
        if (lowered.StartsWith("viz_", StringComparison.Ordinal))
        {
            int slash = lowered.IndexOf('_', 4);
            string idText = slash >= 0 ? lowered.Substring(4, slash - 4) : lowered.Substring(4);
            int id;
            if (int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                return id;
            return int.MaxValue;
        }

        Match match = FolderVidRe.Match(lowered);
        if (match.Success)
            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        return int.MaxValue;
    }

    static HashSet<string> LineageEffectRefs(string ucText)
    {
        var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        MatchCollection matches = ReferenceRe.Matches(ucText);
        for (int i = 0; i < matches.Count; i++)
        {
            string value = matches[i].Groups[1].Value;
            if (value.Length > 0)
                refs.Add(value.ToLowerInvariant());
        }

        return refs;
    }

    static bool IsPrimaryInterludeClass(string assetKey, HashSet<string> refs)
    {
        string lowered = assetKey.ToLowerInvariant();
        foreach (string refName in refs)
        {
            if (refName.IndexOf(".dec.", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            if (refName.Split('.')[0] == lowered)
                return true;
        }

        return false;
    }

    static bool TryReadInterludeUc(string resourcesPath, out string ucText)
    {
        ucText = null;
        string ucPath = FindUcPath(resourcesPath);
        if (ucPath == null || !File.Exists(ucPath))
            return false;

        ucText = File.ReadAllText(ucPath);
        return ucText.IndexOf("// Reference:", StringComparison.Ordinal) >= 0 &&
               ucText.IndexOf("lineageeffect", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static string FindUcPath(string resourcesPath)
    {
        string resourcesRoot = Path.Combine(Application.dataPath, "Resources").Replace('\\', '/');
        string normalized = resourcesPath.Replace('\\', '/');
        string prefabStem = Path.GetFileName(normalized);
        string dir = Path.GetDirectoryName(normalized).Replace('\\', '/');
        string parent = Path.GetDirectoryName(dir).Replace('\\', '/');

        string[] candidates =
        {
            parent + "/" + prefabStem + ".uc",
            dir + "/" + prefabStem + ".uc",
            normalized + ".uc",
        };

        for (int i = 0; i < candidates.Length; i++)
        {
            string full = resourcesRoot + "/" + candidates[i];
            if (File.Exists(full))
                return full;
        }

        return null;
    }

    [Serializable]
    sealed class InterludeVfxManifest
    {
        public InterludeVfxEntry[] entries;
    }

    [Serializable]
    sealed class InterludeVfxEntry
    {
        public string folderName;
        public string[] effectClasses;
    }
}