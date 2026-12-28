using System.Collections.Generic;

/// <summary>
/// Merged StatusUpdate attribute rows held until an expected spawn registers (no network DTOs).
/// </summary>
public sealed class PendingSpawnEntityCombatState
{
    readonly Dictionary<int, int> _attributes = new Dictionary<int, int>();
    bool _hpIsSkillCost;

    public bool IsEmpty => _attributes.Count == 0 && !_hpIsSkillCost;

    public bool HpIsSkillCost => _hpIsSkillCost;

    public void MergeAttribute(int attributeId, int value)
    {
        PendingSpawnAttributeMerge.MergeInto(_attributes, attributeId, value);
    }

    public void MergeAttributes(IReadOnlyList<PendingSpawnAttributeRow> attributes, bool hpIsSkillCost)
    {
        if (attributes == null || attributes.Count == 0)
            return;

        var touchedIds = new List<int>(attributes.Count);
        for (int i = 0; i < attributes.Count; i++)
        {
            PendingSpawnAttributeRow row = attributes[i];
            MergeAttribute(row.Id, row.Value);
            touchedIds.Add(row.Id);
        }

        _hpIsSkillCost = PendingSpawnAttributeMerge.MergeHpIsSkillCost(_hpIsSkillCost, hpIsSkillCost, touchedIds);
    }

    /// <summary>Overwrite only presence vitals carried on NpcInfo / CharInfo spawn rows.</summary>
    public void MergePresenceVitals(int maxHp, int curHp, int maxMp, int curMp)
    {
        if (maxHp > 0)
            MergeAttribute(PendingSpawnAttributeMerge.MaxHp, maxHp);
        if (curHp >= 0)
            MergeAttribute(PendingSpawnAttributeMerge.CurHp, curHp);
        // NpcInfo presence overlays HP every wire apply; MP/CP from a deferred StatusUpdate must not be stomped.
        if (maxMp > 0 && !_attributes.ContainsKey(PendingSpawnAttributeMerge.MaxMp))
            MergeAttribute(PendingSpawnAttributeMerge.MaxMp, maxMp);
        if (curMp >= 0 && !_attributes.ContainsKey(PendingSpawnAttributeMerge.CurMp))
            MergeAttribute(PendingSpawnAttributeMerge.CurMp, curMp);
    }

    public void BuildApplyOrder(List<KeyValuePair<int, int>> into)
    {
        PendingSpawnAttributeMerge.CopyApplyOrder(_attributes, into);
    }
}