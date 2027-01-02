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

    /// <summary>
    /// Retail parallel locale table next to the English file (e.g. <c>Questname-e_interlude.txt</c> →
    /// <c>Questname-r_interlude.txt</c>). Used when sparse <c>Data/Meta/&lt;locale&gt;/</c> overlays are absent.
    /// </summary>
    public static string TryResolveRetailLocaleParallelAbsolute(string englishRelativePath, string localeTag)
    {
        if (PlayerLocale.IsDefault(localeTag))
            return null;

        string fileName = Path.GetFileName(englishRelativePath);
        if (!TryMapEnglishFileToRetailParallelName(localeTag, fileName, out string parallelFileName))
            return null;

        string folder = Path.GetDirectoryName(englishRelativePath);
        if (string.IsNullOrEmpty(folder))
            folder = MetaFolderRelative;
        string absolute = Path.Combine(Application.streamingAssetsPath, folder, parallelFileName);
        return File.Exists(absolute) ? absolute : null;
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

        if (string.Equals(englishFileName, "Questname-e_interlude.txt", StringComparison.Ordinal))
        {
            overlayFileName = "Questname_interlude.txt";
            return true;
        }

        if (string.Equals(englishFileName, "ActionName-Interlude-eu.txt", StringComparison.Ordinal))
        {
            overlayFileName = "ActionName-Interlude.txt";
            return true;
        }

        return false;
    }

    internal static bool TryMapEnglishFileToRetailParallelName(
        string localeTag,
        string englishFileName,
        out string parallelFileName)
    {
        parallelFileName = null;
        if (string.IsNullOrEmpty(englishFileName) || PlayerLocale.IsDefault(localeTag))
            return false;

        const string eUnderscore = "-e_";
        int marker = englishFileName.IndexOf(eUnderscore, StringComparison.Ordinal);
        if (marker >= 0)
        {
            string retailTag = RetailDatLanguageSuffix(localeTag);
            parallelFileName = englishFileName.Substring(0, marker)
                + "-"
                + retailTag
                + "_"
                + englishFileName.Substring(marker + eUnderscore.Length);
            return true;
        }

        if (englishFileName.EndsWith("-eu.txt", StringComparison.Ordinal))
        {
            parallelFileName = englishFileName.Substring(0, englishFileName.Length - "-eu.txt".Length)
                + "-"
                + RetailDatLanguageSuffix(localeTag)
                + ".txt";
            return true;
        }

        return false;
    }

    /// <summary>Interlude retail dat suffix for player locale (e.g. <c>ru</c> → <c>r</c> in <c>Questname-r_*.txt</c>).</summary>
    static string RetailDatLanguageSuffix(string localeTag) =>
        localeTag == "ru" ? "r" : localeTag;
}