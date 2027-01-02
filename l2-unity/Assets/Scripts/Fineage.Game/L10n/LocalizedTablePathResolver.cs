using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Resolves StreamingAssets paths for Interlude meta tables with optional per-locale overlays under
/// <c>Data/Meta/&lt;locale&gt;/</c>. English canonical files stay at <c>Data/Meta/*-e.tsv</c> (or itemname English name).
/// </summary>
public static class LocalizedTablePathResolver
{
    public const string MetaFolderRelative = "Data/Meta";

    /// <summary>Absolute path to the English table file (always required at runtime).</summary>
    public static string EnglishAbsolutePath(string englishRelativePath)
    {
        return Path.Combine(Application.streamingAssetsPath, englishRelativePath);
    }

    /// <summary>
    /// Relative overlay path when a locale file exists, otherwise <c>null</c> (caller keeps English-only data).
    /// </summary>
    public static string TryResolveLocaleOverlayRelative(string englishRelativePath, string localeTag)
    {
        if (PlayerLocale.IsDefault(localeTag))
            return null;

        string fileName = Path.GetFileName(englishRelativePath);
        if (!TryMapEnglishFileToOverlayName(fileName, out string overlayFileName))
            return null;

        string overlayRelative = Path.Combine(MetaFolderRelative, localeTag, overlayFileName);
        string absolute = Path.Combine(Application.streamingAssetsPath, overlayRelative);
        return File.Exists(absolute) ? overlayRelative : null;
    }

    /// <summary>Absolute path to locale overlay when present; otherwise <c>null</c>.</summary>
    public static string TryResolveLocaleOverlayAbsolute(string englishRelativePath, string localeTag)
    {
        string relative = TryResolveLocaleOverlayRelative(englishRelativePath, localeTag);
        return relative == null ? null : Path.Combine(Application.streamingAssetsPath, relative);
    }

    /// <summary>Active player language tag normalized for meta tables.</summary>
    public static string ActiveLocaleTag() => PlayerLanguage.Tag;

    internal static bool TryMapEnglishFileToOverlayName(string englishFileName, out string overlayFileName)
    {
        overlayFileName = null;
        if (string.IsNullOrEmpty(englishFileName))
            return false;

        if (englishFileName.EndsWith("-e.tsv", StringComparison.Ordinal))
        {
            overlayFileName = englishFileName.Substring(0, englishFileName.Length - "-e.tsv".Length) + ".tsv";
            return true;
        }

        if (string.Equals(englishFileName, "Itemname-e_interlude.txt", StringComparison.Ordinal))
        {
            overlayFileName = "Itemname_interlude.txt";
            return true;
        }

        return false;
    }
}