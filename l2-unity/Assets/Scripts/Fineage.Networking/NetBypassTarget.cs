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
        /// <summary>
        /// No NPC page is open and the link does not name its NPC. Retail still sends it: the server checks the link
        /// against the HTML it last showed (Mobius <c>Player.validateHtmlAction</c>, Player.java:11220) and runs
        /// handlers such as <c>player_help</c> with no NPC (RequestBypassToServer.java:238-247). Sent with NPC 0.
        /// </summary>
        SendWithoutNpc,
        /// <summary>
        /// No HTML window is open, the link does not name an NPC, and it is not an admin or community-board command.
        /// Retail only receives bypasses from an open page or chat GM commands; do not send this silently.
        /// </summary>
        Refuse,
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
    static string WithoutBypassPrefix(string bypass)
    {
        string text = (bypass ?? "").Trim();
        if (text.StartsWith("bypass -h ", StringComparison.OrdinalIgnoreCase))
            return text.Substring("bypass -h ".Length).TrimStart();
        if (text.StartsWith("bypass ", StringComparison.OrdinalIgnoreCase))
            return text.Substring("bypass ".Length).TrimStart();
        return text;
    }

    public static string CommandWord(string bypass)
    {
        string text = WithoutBypassPrefix(bypass);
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

    public static Resolution Resolve(string bypass, int activeNpcObjectId, bool htmlWindowsOpen)
    {
        if (NeedsNoNpc(bypass))
            return new Resolution(Kind.Send, 0);
        if (activeNpcObjectId > 0)
            return new Resolution(Kind.Send, activeNpcObjectId);
        if (WithoutBypassPrefix(bypass).StartsWith("npc_", StringComparison.OrdinalIgnoreCase))
            return new Resolution(Kind.Send, 0); // the link names its NPC; the zone reads the id from it
        if (htmlWindowsOpen)
            return new Resolution(Kind.SendWithoutNpc, 0);
        return new Resolution(Kind.Refuse, 0);
    }

    /// <summary>LogError text when <see cref="Kind.Refuse"/>; tested by EditMode guards.</summary>
    public static string RefuseLogMessage(string bypass, int activeNpcObjectId, bool htmlWindowsOpen)
    {
        return "[npc-link] bypass '" + (bypass ?? "") + "' not sent: no NPC page is open " +
            "(ActiveNpcObjectId=" + activeNpcObjectId + ", WindowsOpen=" + htmlWindowsOpen +
            "); open the HTML window that owns this link or use an npc_-prefixed / admin / _bbs link.";
    }
}
