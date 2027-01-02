using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// Qualifies UE2 object references inside a texture package props chain to the
/// committed <see cref="L2TwoSidedMaterials.PropsIndexRelative"/> keys (package,
/// package.group.name, and unique group.name aliases). Mirrors
/// tools/interlude-extract/material_props.PropsRefCatalog for runtime evaluation.
/// </summary>
public static class L2Ue2PropsRefCatalog
{
    public struct IndexRow
    {
        public string Package;
        public string Name;
        public string Group;
        public bool IsChainKind;
    }

    sealed class Row
    {
        public string Package;
        public string Name;
        public string Group;
    }

    static Dictionary<string, string> _canonicalByKey;
    static HashSet<string> _knownPackages;
    static Dictionary<string, Row> _byPkgGroupName;
    static Dictionary<string, string> _uniqueGroupNameAlias;

    public static void Rebuild(IReadOnlyList<IndexRow> rows)
    {
        _canonicalByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _knownPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _byPkgGroupName = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
        var groupNameOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var groupNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < rows.Count; i++)
        {
            IndexRow row = rows[i];
            if (string.IsNullOrEmpty(row.Package) || string.IsNullOrEmpty(row.Name))
                continue;
            if (!row.IsChainKind)
                continue;

            _knownPackages.Add(row.Package);
            RegisterKey(row.Package + "." + row.Name);
            if (!string.IsNullOrEmpty(row.Group))
            {
                string canonicalGrouped = row.Package + "." + row.Group + "." + row.Name;
                RegisterKey(canonicalGrouped);
                string gk = row.Group + "." + row.Name;
                _byPkgGroupName[row.Package + "\0" + row.Group + "\0" + row.Name] = new Row
                {
                    Package = row.Package,
                    Name = row.Name,
                    Group = row.Group,
                };
                if (!groupNameCounts.TryGetValue(gk, out int count))
                    count = 0;
                groupNameCounts[gk] = count + 1;
                if (count == 0)
                    groupNameOwners[gk] = canonicalGrouped;
                else
                    groupNameOwners.Remove(gk);
            }
        }

        _uniqueGroupNameAlias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, int> pair in groupNameCounts)
        {
            if (pair.Value != 1)
                continue;
            if (groupNameOwners.TryGetValue(pair.Key, out string canonical))
                _uniqueGroupNameAlias[pair.Key] = canonical;
        }
    }

    static void RegisterKey(string key)
    {
        if (string.IsNullOrEmpty(key))
            return;
        _canonicalByKey[key] = key;
    }

    /// <summary>
    /// Resolve a reference string to a props dictionary key and body, using package-scoped rules.
    /// </summary>
    public static bool TryResolveProps(
        string ownerPackage,
        string referencePath,
        IReadOnlyDictionary<string, string> propsByKey,
        out string qualifiedKey,
        out string body)
    {
        qualifiedKey = referencePath;
        body = null;
        if (propsByKey == null || string.IsNullOrEmpty(referencePath))
            return false;

        if (TryGetBody(propsByKey, referencePath, out qualifiedKey, out body))
            return true;

        foreach (string candidate in QualifyCandidates(ownerPackage, referencePath))
        {
            if (TryGetBody(propsByKey, candidate, out qualifiedKey, out body))
                return true;
        }

        return false;
    }

    static bool TryGetBody(
        IReadOnlyDictionary<string, string> propsByKey,
        string key,
        out string qualifiedKey,
        out string body)
    {
        qualifiedKey = key;
        body = null;
        if (string.IsNullOrEmpty(key))
            return false;
        if (propsByKey.TryGetValue(key, out body))
            return true;
        if (_canonicalByKey != null
            && _canonicalByKey.TryGetValue(key, out string canonical)
            && !string.Equals(canonical, key, StringComparison.OrdinalIgnoreCase)
            && propsByKey.TryGetValue(canonical, out body))
        {
            qualifiedKey = canonical;
            return true;
        }
        if (_canonicalByKey != null && _canonicalByKey.TryGetValue(key, out canonical))
        {
            qualifiedKey = canonical;
            if (propsByKey.TryGetValue(canonical, out body))
                return true;
        }
        return false;
    }

    static IEnumerable<string> QualifyCandidates(string ownerPackage, string path)
    {
        if (string.IsNullOrEmpty(path) || path.StartsWith("export:", StringComparison.Ordinal))
            yield break;

        if (_canonicalByKey != null && _canonicalByKey.TryGetValue(path, out string canonical))
            yield return canonical;

        string[] parts = path.Split('.');
        var nonEmpty = new List<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            if (!string.IsNullOrEmpty(parts[i]))
                nonEmpty.Add(parts[i]);
        }
        parts = nonEmpty.ToArray();
        if (parts.Length == 0)
            yield break;

        string owner = ownerPackage ?? "";
        if (parts.Length == 1 && !string.IsNullOrEmpty(owner))
            yield return owner + "." + parts[0];

        if (parts.Length >= 2)
        {
            string groupName = parts[0] + "." + parts[1];
            if (_uniqueGroupNameAlias != null
                && _uniqueGroupNameAlias.TryGetValue(groupName, out string alias))
                yield return alias;

            if (!string.IsNullOrEmpty(owner))
            {
                if (_byPkgGroupName != null
                    && _byPkgGroupName.TryGetValue(owner + "\0" + parts[0] + "\0" + parts[1], out Row row))
                    yield return row.Package + "." + row.Group + "." + row.Name;

                yield return owner + "." + path;
                yield return owner + "." + parts[parts.Length - 1];

                if (parts.Length == 2)
                    yield return owner + "." + parts[0] + "." + parts[1];
            }

            if (_knownPackages != null && _knownPackages.Contains(parts[0]))
                yield return path;

            if (_uniqueGroupNameAlias != null)
            {
                for (int len = 2; len <= parts.Length; len++)
                {
                    string tail = string.Join(".", parts, parts.Length - len, len);
                    if (_uniqueGroupNameAlias.TryGetValue(tail, out string tailAlias))
                        yield return tailAlias;
                }
            }

            yield return string.Join(".", parts);
        }
    }
}