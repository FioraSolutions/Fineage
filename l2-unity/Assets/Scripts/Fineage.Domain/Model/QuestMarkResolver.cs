using System;
using System.Collections.Generic;

/// <summary>Overhead quest mark an NPC shows (retail CreateOverHeadAlarm skin index).</summary>
public enum QuestMarkKind
{
    None = -1,
    /// <summary>mark_type 0 present → e_t01 (orange).</summary>
    Normal = 0,
    /// <summary>every passing quest has mark_type 1 → e_t00 (cyan).</summary>
    AllMarkType1 = 1,
}

/// <summary>Player facts the retail check reads.</summary>
public interface IQuestMarkPlayer
{
    int Level { get; }
    int ClassId { get; }
    bool IsActive(int questId);
    /// <summary>OneTimeQuest bit (see <see cref="QuestMarkResolver.CompletedBitIndex"/>).</summary>
    bool IsCleared(int questId);
    bool HasItem(int itemId);
}

/// <summary>
/// 1:1 port of Engine.dll <c>IsShowQuestMark</c> (0x1062ae30). For each quest id of the NPC's npcgrp list,
/// with q = that quest's questname step-1 row, the quest passes when:
/// lvl_min ≤ level ≤ lvl_max (lvl_max 0 = no cap); class_limit empty or contains the class;
/// its OneTimeQuest bit is clear; it is not in the active journal; cleared_quest 0 or that quest's bit set;
/// have_item empty, or (or_and 0) any listed item held, or (or_and 1) the LAST listed item held (retail quirk).
/// No passing quest → <see cref="QuestMarkKind.None"/>; all passing quests mark_type 1 →
/// <see cref="QuestMarkKind.AllMarkType1"/>; otherwise <see cref="QuestMarkKind.Normal"/>.
/// </summary>
public static class QuestMarkResolver
{
    /// <summary>OneTimeQuest bitmap size in bytes (1024 bits).</summary>
    public const int CompletedMaskBytes = 128;

    public static QuestMarkKind Resolve(IReadOnlyList<int> npcQuestIds, Func<int, QuestName> step1Row, IQuestMarkPlayer player)
    {
        if (npcQuestIds == null)
            throw new ArgumentNullException(nameof(npcQuestIds));
        if (step1Row == null)
            throw new ArgumentNullException(nameof(step1Row));
        if (player == null)
            throw new ArgumentNullException(nameof(player));

        bool any = false;
        bool allType1 = true;
        for (int i = 0; i < npcQuestIds.Count; i++)
        {
            int questId = npcQuestIds[i];
            QuestName q = step1Row(questId);
            if (q == null)
                throw new InterludeDataMissingException("questname step-1 row", questId.ToString(), "Data/Meta/Questname-e_interlude.txt", "[QuestMark] npcgrp quest list names a quest with no step-1 row.");
            if (!Passes(questId, q, player))
                continue;
            any = true;
            if (q.MarkType != 1)
                allType1 = false;
        }

        if (!any)
            return QuestMarkKind.None;
        return allType1 ? QuestMarkKind.AllMarkType1 : QuestMarkKind.Normal;
    }

    public static bool Passes(int questId, QuestName q, IQuestMarkPlayer player)
    {
        int level = player.Level;
        if (level < q.LvlMin)
            return false;
        if (q.LvlMax > 0 && level > q.LvlMax)
            return false;

        if (q.ClassLimit.Count > 0 && !Contains(q.ClassLimit, player.ClassId))
            return false;

        if (player.IsCleared(questId))
            return false;
        if (player.IsActive(questId))
            return false;

        if (q.ClearedQuest > 0 && !player.IsCleared(q.ClearedQuest))
            return false;

        IReadOnlyList<int> items = q.HaveItems;
        if (items.Count > 0)
        {
            if (q.OrAnd == 1)
            {
                if (!player.HasItem(items[items.Count - 1]))
                    return false;
            }
            else
            {
                bool held = false;
                for (int i = 0; i < items.Count && !held; i++)
                    held = player.HasItem(items[i]);
                if (!held)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Engine.dll 0x1060faf0 fold: ids 10255..11023 map to id-10000; byte id&gt;&gt;3, bit id&amp;7.
    /// Returns -1 when the id has no bit (outside 0..1023 after the fold). Same fold as backend QuestMachine.CompletedBitIndex.
    /// </summary>
    public static int CompletedBitIndex(int questId)
    {
        int id = (uint)(questId - 10255) <= 768u ? questId - 10000 : questId;
        return id >= 0 && id < CompletedMaskBytes * 8 ? id : -1;
    }

    public static byte[] BuildCompletedMask(IReadOnlyList<int> completedQuestIds)
    {
        var mask = new byte[CompletedMaskBytes];
        if (completedQuestIds == null)
            return mask;
        for (int i = 0; i < completedQuestIds.Count; i++)
        {
            int bit = CompletedBitIndex(completedQuestIds[i]);
            if (bit < 0)
                throw new ArgumentOutOfRangeException(nameof(completedQuestIds), $"[QuestMark] completed quest id={completedQuestIds[i]} has no OneTimeQuest bit (retail mask is {CompletedMaskBytes * 8} bits).");
            mask[bit >> 3] |= (byte)(1 << (bit & 7));
        }
        return mask;
    }

    public static bool IsBitSet(byte[] mask, int questId)
    {
        int bit = CompletedBitIndex(questId);
        return bit >= 0 && mask != null && (mask[bit >> 3] & (1 << (bit & 7))) != 0;
    }

    static bool Contains(IReadOnlyList<int> list, int value)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
                return true;
        }
        return false;
    }
}
