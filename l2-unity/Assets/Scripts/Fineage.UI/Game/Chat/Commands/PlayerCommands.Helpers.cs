using System;

public static partial class PlayerCommands
{
    public static PlayerCommandData GetById(int id)
    {
        if ((uint)id <= MAX_ID)
        {
            var data = _byId[id];
            return data != null && data.Id == id ? data : null;
        }

        return null;
    }

    /// <summary>
    /// Parses a player slash command using exact token boundaries and case-insensitive matching so
    /// <c>/targetnext</c> is never misread as <c>/target</c> and <c>/invite</c>/<c>/leave</c>/<c>/dismiss</c>
    /// match regardless of case. Extracts the trimmed trailing argument when present.
    /// </summary>
    public static bool TryParse(string text, out PlayerCommandData command, out string argument)
    {
        command = null;
        argument = string.Empty;

        if (string.IsNullOrEmpty(text) || text[0] != '/')
            return false;

        // GM commands start with "//" and route via admin bypass, not PlayerCommands.
        if (text.Length > 1 && text[1] == '/')
            return false;

        int tokenEnd = 1;
        while (tokenEnd < text.Length && !char.IsWhiteSpace(text[tokenEnd]))
            tokenEnd++;

        if (tokenEnd <= 1)
            return false;

        string token = text.Substring(0, tokenEnd);
        if (!_byCommand.TryGetValue(token, out command) || command == null)
            return false;

        if (tokenEnd < text.Length)
            argument = text.Substring(tokenEnd).Trim();

        return true;
    }

    public static PlayerCommandData FindByText(string text)
    {
        return TryParse(text, out PlayerCommandData command, out _) ? command : null;
    }
}
