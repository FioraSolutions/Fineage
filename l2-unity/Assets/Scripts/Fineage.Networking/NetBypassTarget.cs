using System;

/// <summary>
/// Which NPC a bypass link is addressed to. One rule for every link the HTML window (or chat) sends as
/// <c>RequestBypassToServer</c>: the zone routes admin and community-board commands without an NPC
/// (Mobius <c>RequestBypassToServer</c>: admin_* and the community-board branch skip the NPC check), every other
/// link belongs to the NPC of the page that is open (<see cref="NetNpcSession.ActiveNpcObjectId"/>).
/// </summary>
public static class NetBypassTarget
{
    public enum Kind
    {
        /// <summary>Send to <see cref="Resolution.NpcObjectId"/>.</summary>
        Send,
        /// <summary>The link needs an NPC but no NPC page is open; nothing can be sent.</summary>
        NoNpc,
    }

    public readonly struct Resolution
    {
        public readonly Kind Kind;
        public readonly int NpcObjectId;

        public Resolution(Kind kind, int npcObjectId)
        {
            Kind = kind;
            NpcObjectId = npcObjectId;
        }
    }

    /// <summary>The command word after <c>bypass</c>/<c>-h</c> and an <c>npc_&lt;id&gt;_</c> prefix, as the zone reads it.</summary>
    public static string CommandWord(string bypass)
    {
        string text = (bypass ?? "").Trim();
        if (text.StartsWith("bypass -h ", StringComparison.OrdinalIgnoreCase))
            text = text.Substring("bypass -h ".Length).TrimStart();
        else if (text.StartsWith("bypass ", StringComparison.OrdinalIgnoreCase))
            text = text.Substring("bypass ".Length).TrimStart();
        if (text.StartsWith("npc_", StringComparison.OrdinalIgnoreCase))
        {
            int split = text.IndexOf('_', 4);
            if (split > 4)
                text = text.Substring(split + 1).TrimStart();
        }

        return text;
    }

    public static bool NeedsNoNpc(string bypass)
    {
        string word = CommandWord(bypass);
        return word.StartsWith("admin_", StringComparison.OrdinalIgnoreCase)
            || word.StartsWith("_bbs", StringComparison.OrdinalIgnoreCase);
    }

    public static Resolution Resolve(string bypass, int activeNpcObjectId)
    {
        if (NeedsNoNpc(bypass))
            return new Resolution(Kind.Send, 0);
        if (activeNpcObjectId > 0)
            return new Resolution(Kind.Send, activeNpcObjectId);
        return new Resolution(Kind.NoNpc, 0);
    }
}
