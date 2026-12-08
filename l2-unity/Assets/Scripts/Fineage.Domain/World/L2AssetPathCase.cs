using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// The one place that maps an asset path spelled the way the original dump spells it
/// (<c>Assets/Resources/Data/Textures/T_oren/OG_52.png</c>) onto the spelling the repository
/// really has on disk (<c>t_oren/OG_52.png</c>).
///
/// Package and group names in the Interlude dumps keep the original capitalisation, while the
/// extracted folders were committed from a case-insensitive disk with mixed spelling
/// (<c>t_oren</c>, <c>T_Rune</c>, <c>lobby_terrain_t</c>). A case-insensitive disk hides that; a
/// case-sensitive one (the Linux CI, any container) does not. Every consumer resolves through
/// <see cref="Resolve"/>, so there is no second matching rule next to it.
///
/// The rule per path segment: an entry with exactly that name wins; otherwise the single entry
/// that differs only by case; two entries that differ only by case throw (the spelling cannot pick
/// one deterministically). A segment with no match leaves the rest of the path as written, so the
/// caller can name the expected path in its own error instead of a guessed one.
/// </summary>
public static class L2AssetPathCase
{
    /// <summary>
    /// Resolve <paramref name="assetRelativePath"/> (forward or back slashes, relative to the
    /// project root) against the disk. <paramref name="exists"/> is true only when every segment,
    /// including the file, was found. The returned path always uses forward slashes.
    /// </summary>
    public static string Resolve(string projectRoot, string assetRelativePath, out bool exists)
    {
        if (string.IsNullOrEmpty(projectRoot))
            throw new ArgumentException("project root is empty", nameof(projectRoot));
        if (string.IsNullOrEmpty(assetRelativePath))
            throw new ArgumentException("asset path is empty", nameof(assetRelativePath));

        string[] segments = assetRelativePath.Replace('\\', '/').Split('/');
        var resolved = new List<string>(segments.Length);
        string current = projectRoot;
        exists = true;

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (segment.Length == 0 || segment == ".")
                continue;

            string real = exists ? FindEntry(current, segment, assetRelativePath) : null;
            if (real == null)
            {
                exists = false;
                resolved.Add(segment);
                continue;
            }

            resolved.Add(real);
            current = Path.Combine(current, real);
        }

        return string.Join("/", resolved);
    }

    /// <summary>Resolved project-relative path, or null when nothing on disk matches it.</summary>
    public static string ResolveExisting(string projectRoot, string assetRelativePath)
    {
        string resolved = Resolve(projectRoot, assetRelativePath, out bool exists);
        return exists ? resolved : null;
    }

    static string FindEntry(string directory, string segment, string assetRelativePath)
    {
        if (!Directory.Exists(directory))
            return null;

        var sameIgnoringCase = new List<string>();
        foreach (string entry in Directory.GetFileSystemEntries(directory))
        {
            string name = Path.GetFileName(entry);
            if (string.Equals(name, segment, StringComparison.Ordinal))
                return name;
            if (string.Equals(name, segment, StringComparison.OrdinalIgnoreCase))
                sameIgnoringCase.Add(name);
        }

        if (sameIgnoringCase.Count > 1)
        {
            throw new InvalidOperationException(
                "asset path " + assetRelativePath + " is ambiguous: '" + string.Join("' and '", sameIgnoringCase)
                + "' in " + directory + " differ only by case. Keep one spelling.");
        }

        return sameIgnoringCase.Count == 1 ? sameIgnoringCase[0] : null;
    }
}
