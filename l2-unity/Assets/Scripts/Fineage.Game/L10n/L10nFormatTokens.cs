using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>Extracts Interlude / C# format placeholders for EN/RU parity checks.</summary>
public static class L10nFormatTokens
{
    static readonly Regex TokenPattern = new Regex(
        @"\$[sc]\d+|%[sdif]|@\d+|\{\d+\}",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<string> Extract(string text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        MatchCollection matches = TokenPattern.Matches(text);
        if (matches.Count == 0)
            return Array.Empty<string>();

        var list = new List<string>(matches.Count);
        for (int i = 0; i < matches.Count; i++)
            list.Add(matches[i].Value);
        return list;
    }

    /// <summary>True when both strings carry the same placeholder tokens in the same order.</summary>
    public static bool PlaceholdersMatch(string english, string localized)
    {
        IReadOnlyList<string> en = Extract(english);
        IReadOnlyList<string> loc = Extract(localized);
        if (en.Count != loc.Count)
            return false;
        for (int i = 0; i < en.Count; i++)
        {
            if (!string.Equals(en[i], loc[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }
}