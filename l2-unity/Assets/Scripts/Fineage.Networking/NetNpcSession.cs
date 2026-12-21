using System;
using System.Collections.Generic;

/// <summary>
/// Talk range and the NPC the open dialog, shop, or warehouse belongs to.
/// Attackable is remembered from <c>NpcInfo</c> so a click can talk instead of swing.
/// </summary>
public static class NetNpcSession
{
    /// <summary>Mobius <c>Npc.INTERACTION_DISTANCE</c>.</summary>
    public const int InteractionDistance = 250;

    static readonly object Gate = new object();
    static readonly Dictionary<int, bool> Attackable = new Dictionary<int, bool>();
    static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
    static readonly Dictionary<int, int> Rhands = new Dictionary<int, int>();
    static readonly Dictionary<int, int> Lhands = new Dictionary<int, int>();

    public static int ActiveNpcObjectId { get; private set; }
    public static int ShopNpcObjectId { get; private set; }
    public static int ShopListId { get; private set; }
    public static bool WindowsOpen { get; private set; }

    public static void Reset()
    {
        lock (Gate)
        {
            Attackable.Clear();
            Names.Clear();
            Rhands.Clear();
            Lhands.Clear();
        }

        ActiveNpcObjectId = 0;
        ShopNpcObjectId = 0;
        ShopListId = 0;
        WindowsOpen = false;
    }

    public static void RememberNpc(int objectId, string name, bool attackable, int rhand = 0, int lhand = 0)
    {
        if (objectId <= 0)
            return;
        lock (Gate)
        {
            Attackable[objectId] = attackable;
            if (!string.IsNullOrEmpty(name))
                Names[objectId] = name;
            if (rhand > 0)
                Rhands[objectId] = rhand;
            if (lhand > 0)
                Lhands[objectId] = lhand;
        }
    }

    /// <summary>Mobius NpcInfo rhand/lhand when the zone sent them; 0 when unknown.</summary>
    public static bool TryGetEquipment(int objectId, out int rhand, out int lhand)
    {
        rhand = 0;
        lhand = 0;
        if (objectId <= 0)
            return false;
        lock (Gate)
        {
            bool hasR = Rhands.TryGetValue(objectId, out rhand);
            bool hasL = Lhands.TryGetValue(objectId, out lhand);
            return hasR || hasL;
        }
    }

    public static void Forget(int objectId)
    {
        lock (Gate)
        {
            Attackable.Remove(objectId);
            Names.Remove(objectId);
            Rhands.Remove(objectId);
            Lhands.Remove(objectId);
        }
    }

    /// <summary>
    /// Known flag wins. When NpcInfo has not arrived, monsters stay attackable and other NPCs do not.
    /// </summary>
    public static bool IsAttackable(int objectId, bool spawnedAsMonster)
    {
        lock (Gate)
        {
            bool flag;
            if (Attackable.TryGetValue(objectId, out flag))
                return flag;
        }

        return spawnedAsMonster;
    }

    public static string NameOf(int objectId)
    {
        lock (Gate)
        {
            string name;
            return Names.TryGetValue(objectId, out name) ? name : "";
        }
    }

    /// <summary>
    /// The page now shown owns the dialog, including a page that has no NPC (NpcObjectId 0: a book item, the GM shop,
    /// the tutorial). Keeping the previous NPC there sent that page's links to an NPC the player was no longer talking to.
    /// </summary>
    public static void OpenDialog(int npcObjectId)
    {
        ActiveNpcObjectId = npcObjectId > 0 ? npcObjectId : 0;
        WindowsOpen = true;
    }

    /// <summary>A page shown without going through an NPC dialog (tutorial, community board): its links have no NPC.</summary>
    public static void OpenNpcLessPage()
    {
        OpenDialog(0);
    }

    public static void OpenShop(int npcObjectId, int listId)
    {
        ActiveNpcObjectId = npcObjectId > 0 ? npcObjectId : 0;
        // Always assign — GM admin_buy uses NpcObjectId 0; leaving a stale merchant id
        // made RequestBuyItem miss the admin path and reject the purchase.
        ShopNpcObjectId = npcObjectId;
        ShopListId = listId;
        WindowsOpen = true;
    }

    public static void CloseWindows()
    {
        WindowsOpen = false;
    }
}

/// <summary>HTML bypass strings the renderer already stripped of a leading <c>bypass -h</c>.</summary>
public static class NetBypass
{
    public const int Talk = 0;
    public const int Teleport = 1;
    public const int SupportMagic = 2;
    public const int GiveBlessing = 3;

    public static string Normalize(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return "";
        string s = command.Trim();
        bool trimmed = true;
        while (trimmed && s.Length > 0)
        {
            trimmed = false;
            if (Starts(s, "bypass -h "))
            {
                s = s.Substring("bypass -h ".Length).Trim();
                trimmed = true;
            }
            else if (Starts(s, "bypass "))
            {
                s = s.Substring("bypass ".Length).Trim();
                trimmed = true;
            }
            else if (Starts(s, "-h "))
            {
                s = s.Substring(3).Trim();
                trimmed = true;
            }
        }

        if (Starts(s, "npc_"))
        {
            int second = s.IndexOf('_', 4);
            int id;
            if (second > 4 && int.TryParse(s.Substring(4, second - 4), out id))
                s = s.Substring(second + 1).Trim();
        }

        return s;
    }

    /// <summary>
    /// The zone expands html template tokens (<c>%objectId%</c> and the other Mobius tokens) before the page is
    /// sent, so a bypass that still carries <c>%name%</c> means the page reached the client unexpanded.
    /// Returns the first such placeholder, or null.
    /// </summary>
    /// <summary>
    /// When non-null, <see cref="NetSession.SendNpcLink"/> must not send and should log this Error string.
    /// </summary>
    public static string ValidateOutboundOrError(int npcObjectId, string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return "[Net] bypass not sent to npc " + npcObjectId + ": empty bypass command.";
        string placeholder = FindUnexpandedPlaceholder(command);
        if (placeholder != null)
        {
            return "[Net] bypass '" + command + "' to npc " + npcObjectId +
                " not sent: unexpanded placeholder " + placeholder +
                " (the zone must expand html template tokens before sending the page).";
        }

        return null;
    }

    public static string FindUnexpandedPlaceholder(string command)
    {
        if (string.IsNullOrEmpty(command))
            return null;
        int start = command.IndexOf('%');
        while (start >= 0)
        {
            int end = start + 1;
            while (end < command.Length && (char.IsLetterOrDigit(command[end]) || command[end] == '_'))
                end++;
            if (end > start + 1 && end < command.Length && command[end] == '%')
                return command.Substring(start, end - start + 1);
            start = command.IndexOf('%', start + 1);
        }

        return null;
    }

    public static int Classify(string command, out string listName, out int locationId)
    {
        listName = "NORMAL";
        locationId = 0;
        string s = Normalize(command);
        if (s.Length == 0)
            return Talk;
        if (EqualsWord(s, "SupportMagic"))
            return SupportMagic;
        if (EqualsWord(s, "GiveBlessing"))
            return GiveBlessing;
        if (Starts(s, "teleport "))
        {
            string rest = s.Substring("teleport ".Length).Trim();
            return ParseTeleport(rest, out listName, out locationId) ? Teleport : Talk;
        }

        if (Starts(s, "goto "))
        {
            string rest = s.Substring("goto ".Length).Trim();
            int only;
            if (int.TryParse(rest, out only))
            {
                listName = "NORMAL";
                locationId = only;
                return Teleport;
            }

            return ParseTeleport(rest, out listName, out locationId) ? Teleport : Talk;
        }

        return Talk;
    }

    static bool ParseTeleport(string rest, out string listName, out int locationId)
    {
        listName = "NORMAL";
        locationId = 0;
        if (string.IsNullOrEmpty(rest))
            return false;
        int space = rest.IndexOf(' ');
        if (space < 0)
            return int.TryParse(rest, out locationId);
        listName = rest.Substring(0, space).Trim();
        return int.TryParse(rest.Substring(space + 1).Trim(), out locationId) && listName.Length > 0;
    }

    static bool Starts(string s, string prefix)
    {
        return s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    static bool EqualsWord(string s, string word)
    {
        return string.Equals(s, word, StringComparison.OrdinalIgnoreCase);
    }
}
