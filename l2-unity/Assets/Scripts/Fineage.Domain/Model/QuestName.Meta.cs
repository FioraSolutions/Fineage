using System.Collections.Generic;

public partial class QuestName
{
    private readonly List<QuestStepItemCount> _requiredItems = new();
    private int _questWorldX;
    private int _questWorldY;
    private int _questWorldZ;

    public int QuestWorldX { get => _questWorldX; set => _questWorldX = value; }
    public int QuestWorldY { get => _questWorldY; set => _questWorldY = value; }
    public int QuestWorldZ { get => _questWorldZ; set => _questWorldZ = value; }

    public bool HasWorldTarget => QuestWorldX != 0 || QuestWorldY != 0;

    /// <summary>get_item_in_quest: UIDATA_QUEST.IsMinimapOnly (FL2QuestData+0x74) — the step target shows on the minimap only, no radar point, no arrow.</summary>
    public bool MinimapOnly { get; set; }

    public IReadOnlyList<QuestStepItemCount> RequiredItemCounts => _requiredItems;

    /// <summary>cnt1 items[] with num_items[]; num ≤ 0 is kept (retail journal: 0 = "no limit", &lt; 0 = "n or more").</summary>
    public void AddRequiredItem(int itemId, int count)
    {
        if (itemId <= 0)
            throw new System.ArgumentOutOfRangeException(nameof(itemId), $"[QuestName] quest {Quest_id} step {QuestProg}: item id {itemId}.");
        _requiredItems.Add(new QuestStepItemCount(itemId, count));
    }
}