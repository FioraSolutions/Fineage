using System.Collections.Generic;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public class PendingSpawnEntityCombatStateTests
{
    [Fact]
    public void Partial_status_rows_merge_by_attribute_id()
    {
        var state = new PendingSpawnEntityCombatState();
        state.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.CurHp, 100),
        }, hpIsSkillCost: false);
        state.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.CurMp, 55),
        }, hpIsSkillCost: false);
        state.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.CurHp, 80),
        }, hpIsSkillCost: false);

        var ordered = new List<KeyValuePair<int, int>>();
        state.BuildApplyOrder(ordered);

        Assert.Equal(80, Value(ordered, PendingSpawnAttributeMerge.CurHp));
        Assert.Equal(55, Value(ordered, PendingSpawnAttributeMerge.CurMp));
    }

    [Fact]
    public void Presence_vitals_replace_only_spawn_carried_rows()
    {
        var state = new PendingSpawnEntityCombatState();
        state.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.PAtk, 500),
        }, hpIsSkillCost: false);
        state.MergePresenceVitals(maxHp: 200, curHp: 150, maxMp: 0, curMp: -1);

        var ordered = new List<KeyValuePair<int, int>>();
        state.BuildApplyOrder(ordered);

        Assert.Equal(200, Value(ordered, PendingSpawnAttributeMerge.MaxHp));
        Assert.Equal(150, Value(ordered, PendingSpawnAttributeMerge.CurHp));
        Assert.Equal(500, Value(ordered, PendingSpawnAttributeMerge.PAtk));
        Assert.False(Contains(ordered, PendingSpawnAttributeMerge.CurMp));
    }

    [Fact]
    public void Later_npc_presence_overwrites_deferred_status_hp()
    {
        var state = new PendingSpawnEntityCombatState();
        state.MergePresenceVitals(maxHp: 2000, curHp: 400, maxMp: 0, curMp: -1);
        state.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.CurHp, 876),
        }, hpIsSkillCost: false);
        state.MergePresenceVitals(maxHp: 2000, curHp: 300, maxMp: 0, curMp: -1);

        var ordered = new List<KeyValuePair<int, int>>();
        state.BuildApplyOrder(ordered);

        Assert.Equal(300, Value(ordered, PendingSpawnAttributeMerge.CurHp));
    }

    [Fact]
    public void Apply_order_places_max_vitals_before_current()
    {
        var state = new PendingSpawnEntityCombatState();
        state.MergeAttribute(PendingSpawnAttributeMerge.CurHp, 900);
        state.MergeAttribute(PendingSpawnAttributeMerge.MaxHp, 1000);

        var ordered = new List<KeyValuePair<int, int>>();
        state.BuildApplyOrder(ordered);

        Assert.Equal(PendingSpawnAttributeMerge.MaxHp, ordered[0].Key);
        Assert.Equal(PendingSpawnAttributeMerge.CurHp, ordered[1].Key);
    }

    static int Value(List<KeyValuePair<int, int>> rows, int id)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Key == id)
                return rows[i].Value;
        }

        return -1;
    }

    static bool Contains(List<KeyValuePair<int, int>> rows, int id) => Value(rows, id) >= 0;
}