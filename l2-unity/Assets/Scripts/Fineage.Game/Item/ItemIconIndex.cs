using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// One rule for turning a UE2 icon reference into the icon asset: Interlude addresses an object
/// as <c>Package.Name</c> (or a bare <c>Name</c>), and the client treats those names as
/// case-insensitive. The repo stores every icon under the one canonical file name it has in the
/// original <c>Icon.utx</c>, and a lookup is the object name compared without case through one
/// name-to-Resources-path index.
///
/// The index is a committed manifest, not a directory scan: <c>Resources.Load</c> cannot list a
/// folder on every platform, and matching a reference against the file system is what breaks on
/// a case-sensitive Linux build. If two files hold names that differ only by case, the manifest
/// marks the name as a collision and the lookup refuses it, naming both files, instead of
/// taking whichever the OS returned first.
/// </summary>
public static class ItemIconIndex
{
    public const string Folder = "Data/SysTextures/Icon";
    public const string ManifestPath = Folder + "/_icon-index";

    static readonly object Gate = new object();
    static Dictionary<string, string> _byName;      // lowercase object name -> canonical stem
    static Dictionary<string, List<string>> _collisions;
    static bool _loaded;

    /// <summary>Canonical icon file stems currently indexed (no extension).</summary>
    public static IReadOnlyCollection<string> Names
    {
        get
        {
            EnsureLoaded();
            return _byName.Values;
        }
    }

    /// <summary>Object names held by more than one file that differs only in case.</summary>
    public static IReadOnlyDictionary<string, List<string>> Collisions
    {
        get
        {
            EnsureLoaded();
            return _collisions;
        }
    }

    /// <summary>
    /// <c>Package.Name</c> to <c>Name</c>. A UE2 object reference may carry a package prefix
    /// (<c>icon.</c>, <c>BranchIcon.Icon.</c>); the icon asset is the object name only.
    /// </summary>
    public static string ObjectName(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return "";
        int dot = reference.LastIndexOf('.');
        return (dot >= 0 ? reference.Substring(dot + 1) : reference).Trim();
    }

    /// <summary>
    /// Resolves a reference to a Resources path. False with a reason when the client cannot serve
    /// the name: it is missing, or two files hold it and differ only by case.
    /// </summary>
    /// <summary>Loads a texture after <see cref="TryGetResourcePath"/>; the one Resources.Load entry for icons.</summary>
    public static bool TryLoadTexture(string reference, out Texture2D texture, out string error)
    {
        if (!TryGetResourcePath(reference, out string resourcePath, out error))
        {
            texture = null;
            return false;
        }

        texture = Resources.Load<Texture2D>(resourcePath);
        if (texture != null)
        {
            error = null;
            return true;
        }

        error = "Resources.Load returned null for Resources/" + resourcePath;
        texture = null;
        return false;
    }

    public static bool TryGetResourcePath(string reference, out string resourcePath, out string error)
    {
        EnsureLoaded();
        resourcePath = null;
        string name = ObjectName(reference);
        if (name.Length == 0)
        {
            error = "the reference has no object name";
            return false;
        }
        string key = name.ToLowerInvariant();
        if (_collisions.TryGetValue(key, out List<string> files))
        {
            error = "icon name '" + name + "' matches files that differ only by case ("
                + string.Join(", ", files) + "); a case-sensitive build cannot pick one";
            return false;
        }
        if (_byName.TryGetValue(key, out string canonical))
        {
            resourcePath = Folder + "/" + canonical;
            error = null;
            return true;
        }
        error = "no icon file named '" + name + "' under " + Folder;
        return false;
    }

    /// <summary>Drops the cache so the next lookup re-reads the manifest (editor after an import).</summary>
    public static void Reload()
    {
        lock (Gate)
        {
            _loaded = false;
            _byName = null;
            _collisions = null;
        }
    }

    static void EnsureLoaded()
    {
        lock (Gate)
        {
            if (_loaded)
                return;
            _loaded = true;
            _byName = new Dictionary<string, string>(StringComparer.Ordinal);
            _collisions = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            TextAsset manifest = Resources.Load<TextAsset>(ManifestPath);
            if (manifest == null)
            {
                Debug.LogError("[IconIndex] manifest missing at Resources/" + ManifestPath
                    + ".txt; every icon lookup fails. Run tools/interlude-extract/build_icon_index.py");
                return;
            }
            string[] lines = manifest.text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0)
                {
                    Debug.LogError("[IconIndex] manifest line " + (i + 1) + " unparseable: " + line);
                    continue;
                }
                string stem = line.Substring(0, tab);
                string key = line.Substring(tab + 1).Trim().ToLowerInvariant();
                bool collision = key.Length > 0 && key[0] == '!';
                if (collision)
                {
                    key = key.Substring(1);
                    if (!_collisions.TryGetValue(key, out List<string> files))
                    {
                        files = new List<string>();
                        _collisions.Add(key, files);
                    }
                    files.Add(stem);
                    continue;
                }
                _byName[key] = stem;
            }
            foreach (KeyValuePair<string, List<string>> pair in _collisions)
            {
                Debug.LogError("[IconIndex] icon name collision, files differ only by case: "
                    + string.Join(", ", pair.Value));
            }
        }
    }
}
