using System;
using System.Collections.Generic;

/// <summary>
/// questname step-1 columns read by the retail quest mark check (Engine.dll IsShowQuestMark 0x1062ae30):
/// class_limit (cnt3 + req_class[]), have_item (cnt4 + req_item[]), cleared_quest (req_quest_complete),
/// or_and (UNK_3) and mark_type (clan_pet_quest).
/// </summary>
public partial class QuestName
{
    private int[] _classLimit = Array.Empty<int>();
    private int[] _haveItems = Array.Empty<int>();

    /// <summary>Class ids allowed to see the mark; empty = no class limit.</summary>
    public IReadOnlyList<int> ClassLimit => _classLimit;

    /// <summary>Item ids from req_item[]; empty = no item requirement.</summary>
    public IReadOnlyList<int> HaveItems => _haveItems;

    /// <summary>Quest id that must already be cleared (OneTimeQuest bit set); 0 = none.</summary>
    public int ClearedQuest { get; set; }

    /// <summary>0 = any of <see cref="HaveItems"/>; 1 = retail checks only the last listed item.</summary>
    public int OrAnd { get; set; }

    /// <summary>Retail mark_type: 1 selects the cyan mark (e_t00), 0 the orange one (e_t01).</summary>
    public int MarkType => ClanPetQuest;

    public void SetClassLimit(int[] classIds) => _classLimit = classIds ?? throw new ArgumentNullException(nameof(classIds));

    public void SetHaveItems(int[] itemIds) => _haveItems = itemIds ?? throw new ArgumentNullException(nameof(itemIds));
}
