using System.Collections.Generic;

/// <summary>
/// Attribute-row merge for deferred spawn vitals (same per-id semantics as zone StatusUpdate coalesce).
/// </summary>
public static class PendingSpawnAttributeMerge
{
    public const int CurHp = 0x09;
    public const int MaxHp = 0x0a;
    public const int CurMp = 0x0b;
    public const int MaxMp = 0x0c;
    public const int CurCp = 0x21;
    public const int MaxCp = 0x22;
    public const int PAtk = 0x11;

    public static void MergeInto(Dictionary<int, int> map, int attributeId, int value)
    {
        if (map == null)
            return;
        map[attributeId] = value;
    }

    public static void MergeInto(Dictionary<int, int> map, IEnumerable<KeyValuePair<int, int>> rows)
    {
        if (map == null || rows == null)
            return;
        foreach (KeyValuePair<int, int> row in rows)
            map[row.Key] = row.Value;
    }

  public static bool MergeHpIsSkillCost(bool priorFlag, bool incomingFlag, IEnumerable<int> incomingIds)
    {
        if (ContainsAttribute(incomingIds, CurHp))
            return incomingFlag;
        return priorFlag;
    }

    static bool ContainsAttribute(IEnumerable<int> ids, int attributeId)
    {
        if (ids == null)
            return false;
        foreach (int id in ids)
        {
            if (id == attributeId)
                return true;
        }
        return false;
    }

    /// <summary>Apply maximum vitals before current so Cur* is not clamped to a stale Max*.</summary>
    public static void CopyApplyOrder(Dictionary<int, int> source, List<KeyValuePair<int, int>> into)
    {
        if (source == null || into == null || source.Count == 0)
            return;

        AppendIfPresent(source, into, MaxHp);
        AppendIfPresent(source, into, CurHp);
        AppendIfPresent(source, into, MaxMp);
        AppendIfPresent(source, into, CurMp);
        AppendIfPresent(source, into, MaxCp);
        AppendIfPresent(source, into, CurCp);

        foreach (KeyValuePair<int, int> row in source)
        {
            int id = row.Key;
            if (id is MaxHp or CurHp or MaxMp or CurMp or MaxCp or CurCp)
                continue;
            into.Add(row);
        }
    }

    static void AppendIfPresent(Dictionary<int, int> source, List<KeyValuePair<int, int>> into, int id)
    {
        if (source.TryGetValue(id, out int value))
            into.Add(new KeyValuePair<int, int>(id, value));
    }
}