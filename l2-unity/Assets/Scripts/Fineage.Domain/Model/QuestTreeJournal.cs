using System;
using System.Collections.Generic;

/// <summary>What QuestTreeWnd.UpdateTargetInfo hands to QuestAPI.SetQuestTargetInfo for one journal step.</summary>
public readonly struct QuestTreeTargetInfo
{
    public QuestTreeTargetInfo(int questId, int x, int y, int z, bool showInRadar, bool showArrow)
    {
        QuestId = questId;
        X = x;
        Y = y;
        Z = z;
        ShowInRadar = showInRadar;
        ShowArrow = showArrow;
    }

    public int QuestId { get; }
    public int X { get; }
    public int Y { get; }
    public int Z { get; }
    public bool ShowInRadar { get; }
    public bool ShowArrow { get; }
}

/// <summary>
/// Pure rules of the retail journal tab (Interface.u QuestTreeWnd.uc + nwindow.dll UIDATA_QUEST), shared by the tree view and tests.
/// </summary>
public static class QuestTreeJournal
{
    /// <summary>QUESTTREEWND_MAX_COUNT.</summary>
    public const int MaxQuests = 25;

    /// <summary>
    /// Journal steps for one QuestList row (L2 QuestList int: cond, or <c>0x80000000 | flags</c> where bit n-1 = step n is shown).
    /// The engine expands it into one event 710 row per step; the last one is the current step.
    /// </summary>
    public static IReadOnlyList<int> Steps(int cond, int questId)
    {
        if (cond == 0)
            throw new ArgumentException($"[QuestTree] quest {questId}: QuestList cond 0 has no journal step.", nameof(cond));

        var steps = new List<int>();
        if ((cond & unchecked((int)0x80000000)) != 0)
        {
            for (int bit = 0; bit < 31; bit++)
            {
                if ((cond & (1 << bit)) != 0)
                    steps.Add(bit + 1);
            }

            if (steps.Count == 0)
                throw new ArgumentException($"[QuestTree] quest {questId}: QuestList state flags 0x{cond:X8} have no step bit.", nameof(cond));
            return steps;
        }

        if (cond < 0)
            throw new ArgumentException($"[QuestTree] quest {questId}: QuestList cond {cond} is negative.", nameof(cond));
        for (int s = 1; s <= cond; s++)
            steps.Add(s);
        return steps;
    }

    /// <summary>Quest node level line: "(sys922:min~max)", "(sys922:min sys859)" or "(sys922:sys866)".</summary>
    public static string LevelLine(int lvlMin, int lvlMax, Func<int, string> sysString)
    {
        string level = Sys(sysString, 922);
        if (lvlMax > 0 && lvlMin > 0)
            return $"({level}:{lvlMin}~{lvlMax})";
        if (lvlMin > 0)
            return $"({level}:{lvlMin} {Sys(sysString, 859)})";
        return $"({level}:{Sys(sysString, 866)})";
    }

    /// <summary>
    /// Item count template: need &gt; 0 "(%s/need)", need == 0 "(%s/sys858)", need &lt; 0 "(%s/|need|sys859)" (no space, as retail).
    /// <paramref name="showCompleted"/> (Completed &amp;&amp; IsShowableItemNumQuest) puts sys898 in place of %s.
    /// </summary>
    public static string ItemCountTemplate(int need, bool showCompleted, Func<int, string> sysString)
    {
        string have = showCompleted ? Sys(sysString, 898) : "%s";
        if (need > 0)
            return $"({have}/{need})";
        if (need == 0)
            return $"({have}/{Sys(sysString, 858)})";
        return $"({have}/{-need}{Sys(sysString, 859)})";
    }

    /// <summary>UpdateItemCount: first "%s" replaced by the inventory count.</summary>
    public static string ItemCountText(string template, long count)
    {
        int pos = template.IndexOf("%s", StringComparison.Ordinal);
        return pos < 0 ? template : template.Substring(0, pos) + count + template.Substring(pos + 2);
    }

    /// <summary>quest_type 0..3 → the two 11x11 InfoIcon ids (4|3 = party|solo, then 1|2 = repeatable|one time).</summary>
    public static (int first, int second) TypeIcons(int questType, int questId)
    {
        return questType switch
        {
            0 => (4, 1),
            1 => (4, 2),
            2 => (3, 1),
            3 => (3, 2),
            _ => throw new ArgumentOutOfRangeException(nameof(questType), $"[QuestTree] quest {questId}: quest_type {questType} is not 0..3.")
        };
    }

    /// <summary>
    /// UpdateTargetInfo for the expanded quest's last step: no target name → off (null); get_item_in_quest (IsMinimapOnly,
    /// FL2QuestData+0x74) → radar/arrow off; otherwise both on. Retail never parses Completed here (always 0).
    /// </summary>
    public static QuestTreeTargetInfo? Target(int questId, QuestName step)
    {
        if (step == null)
            throw new ArgumentNullException(nameof(step), $"[QuestTree] quest {questId}: no questname step for the target.");
        if (string.IsNullOrEmpty(step.EntityName))
            return null;
        bool full = !step.MinimapOnly;
        return new QuestTreeTargetInfo(questId, step.QuestWorldX, step.QuestWorldY, step.QuestWorldZ, full, full);
    }

    static string Sys(Func<int, string> sysString, int id)
    {
        string s = sysString(id);
        if (string.IsNullOrEmpty(s))
            throw new InvalidOperationException($"[QuestTree] sysstring {id} is missing (sysstring-e.dat).");
        return s;
    }
}
