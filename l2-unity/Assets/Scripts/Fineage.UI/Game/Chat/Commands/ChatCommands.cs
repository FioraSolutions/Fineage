using System;

public static class ChatCommands
{
    private const int MAX_ID = 9;
    private static readonly ChatCommandData[] _byId;

    static ChatCommands()
    {
        _byId = new ChatCommandData[MAX_ID + 1];

        Register(ChatCommand.SHOUT,    1, "!", "Shout");
        Register(ChatCommand.WHISPER,  2, "\"", "Whisper");
        Register(ChatCommand.PARTY,    3, "#", "Party");
        Register(ChatCommand.CLAN,     4, "@", "Clan");
        Register(ChatCommand.TRADE,    8, "+", "Trade");
        Register(ChatCommand.ALLIANCE, 9, "$", "Alliance");
    }

    private static void Register(ChatCommand type, int id, string prefix, string name)
    {
        _byId[id] = new ChatCommandData(id, type, prefix, name);
    }

    public static ChatCommandData GetById(int id)
    {
        if ((uint)id <= MAX_ID)
        {
            var data = _byId[id];
            return data != null && data.Id == id ? data : null;
        }

        return null;
    }

    public static ChatCommandData FindByText(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        char first = text[0];

        for (int i = 1; i <= MAX_ID; i++)
        {
            var cmd = _byId[i];
            if (cmd != null && cmd.Prefix[0] == first)
                return cmd;
        }

        return null;
    }

    /// <summary>
    /// Parses an outgoing chat line using Interlude channel prefixes (<c>!</c> Shout, <c>"</c> Whisper,
    /// <c>#</c> Party, <c>@</c> Clan, <c>+</c> Trade, <c>$</c> Alliance). Falls back to
    /// <paramref name="fallbackChatTypeId"/> when no prefix is present.
    /// Returns false for empty messages or malformed whispers without target and body.
    /// </summary>
    public static bool TryParseOutgoing(
        int fallbackChatTypeId,
        string rawText,
        out int chatTypeId,
        out string message,
        out string targetName)
    {
        chatTypeId = fallbackChatTypeId;
        message = string.Empty;
        targetName = string.Empty;

        if (string.IsNullOrEmpty(rawText))
            return false;

        ChatCommandData prefixCmd = FindByText(rawText);
        if (prefixCmd == null)
        {
            if (string.IsNullOrWhiteSpace(rawText))
                return false;

            message = rawText;
            return true;
        }

        chatTypeId = prefixCmd.Id;
        string body = rawText.Substring(1);

        if (prefixCmd.Type == ChatCommand.WHISPER)
        {
            int spaceIndex = body.IndexOf(' ');
            if (spaceIndex <= 0)
                return false;

            targetName = body.Substring(0, spaceIndex).Trim();
            message = body.Substring(spaceIndex + 1);
            return targetName.Length > 0 && !string.IsNullOrWhiteSpace(message);
        }

        if (string.IsNullOrWhiteSpace(body))
            return false;

        message = body;
        return true;
    }
}
