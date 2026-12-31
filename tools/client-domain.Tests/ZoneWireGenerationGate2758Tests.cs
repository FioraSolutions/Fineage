using System.Collections.Generic;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>#2758 CL-4b: wire-generation apply gates.</summary>
[Collection(nameof(ZoneWireRegistry2758Collection))]
public sealed class ZoneWireGenerationGate2758Tests
{
    public ZoneWireGenerationGate2758Tests()
    {
        ZoneWireEntityRegistry.Clear();
    }

    [Fact]
    public void After_despawn_same_generation_is_despawned_not_current()
    {
        const int objectId = 9010;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 4);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, 4);

        Assert.Equal(ZoneWireGenerationGate.Relation.Despawned, ZoneWireGenerationGate.Classify(objectId, 4));
        Assert.False(ZoneWireGenerationGate.AllowsEntityDelta(objectId, 4));
    }

    [Fact]
    public void Re_enter_with_same_generation_after_despawn_allows_delta()
    {
        const int objectId = 9011;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 3);
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, 3);
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 3);

        Assert.True(ZoneWireGenerationGate.AllowsEntityDelta(objectId, 3));
    }

    [Fact]
    public void Despawn_classify_before_note_stale_does_not_delete_current_row()
    {
        const int objectId = 9012;
        const uint currentGen = 8;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, currentGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        uint staleGen = currentGen - 1;
        var staleRel = ZoneWireGenerationGate.Classify(objectId, staleGen);
        Assert.Equal(ZoneWireGenerationGate.Relation.Stale, staleRel);
        Assert.False(ZoneWireGenerationGate.AllowsDespawnWorldDelete(objectId, staleGen));
        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out _));

        Assert.True(ZoneWireGenerationGate.AllowsDespawnWorldDelete(objectId, currentGen));
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, currentGen);
        Assert.False(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out _));
        Assert.Equal(ZoneWireGenerationGate.Relation.Despawned, ZoneWireGenerationGate.Classify(objectId, currentGen));
    }

    [Fact]
    public void StatusUpdate_after_spawn_presence_registration_allows_delta_while_world_pending()
    {
        const int objectId = 9013;
        const uint gen = 6;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, gen);

        Assert.True(ZoneWireGenerationGate.AllowsEntityDelta(objectId, gen));

        var pending = new PendingSpawnEntityCombatState();
        pending.MergeAttributes(new[]
        {
            new PendingSpawnAttributeRow(PendingSpawnAttributeMerge.CurHp, 432),
        }, hpIsSkillCost: false);
        var ordered = new List<KeyValuePair<int, int>>();
        pending.BuildApplyOrder(ordered);
        Assert.Equal(432, ordered.Find(p => p.Key == PendingSpawnAttributeMerge.CurHp).Value);
    }

    [Fact]
    public void Zero_wire_generation_does_not_note_presence()
    {
        const int objectId = 9014;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 0);
        Assert.False(ZoneWireEntityRegistry.HasSlot(objectId));
    }

    [Fact]
    public void Stale_generation_blocks_entity_delta()
    {
        const int objectId = 9001;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 5);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.False(ZoneWireGenerationGate.AllowsEntityDelta(objectId, 4));
        Assert.Equal(ZoneWireGenerationGate.Relation.Stale, ZoneWireGenerationGate.Classify(objectId, 4));
    }

    [Fact]
    public void Current_generation_allows_entity_delta()
    {
        const int objectId = 9002;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 2);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireGenerationGate.AllowsEntityDelta(objectId, 2));
    }

    [Fact]
    public void Newer_generation_blocks_entity_delta_until_presence_refresh()
    {
        const int objectId = 9003;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 1);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.False(ZoneWireGenerationGate.AllowsEntityDelta(objectId, 3));
        Assert.True(ZoneWireGenerationGate.AllowsPresenceRefresh(objectId, 3));
    }

    [Fact]
    public void Zero_spawn_generation_rejects()
    {
        Assert.True(ZoneWireGenerationGate.RejectsSpawn(0));
        Assert.False(ZoneWireGenerationGate.RejectsSpawn(1));
    }

    [Fact]
    public void Despawn_delete_only_on_current_generation()
    {
        const int objectId = 9004;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 7);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireGenerationGate.AllowsDespawnWorldDelete(objectId, 7));
        Assert.False(ZoneWireGenerationGate.AllowsDespawnWorldDelete(objectId, 6));
    }

    [Fact]
    public void Self_sheet_without_generation_when_registry_empty()
    {
        const int selfId = 42;
        Assert.True(ZoneWireGenerationGate.AllowsSelfSheetWithoutGeneration(selfId, selfId));
        ZoneWireEntityRegistry.NoteWirePresence(selfId, 1);
        Assert.False(ZoneWireGenerationGate.AllowsSelfSheetWithoutGeneration(selfId, selfId));
    }

    [Fact]
    public void Splash_target_requires_occupied_handle()
    {
        const int objectId = 9005;
        Assert.False(ZoneWireGenerationGate.AllowsAttackSplashTarget(objectId));
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 1);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
        Assert.True(ZoneWireGenerationGate.AllowsAttackSplashTarget(objectId));
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, 1);
        Assert.False(ZoneWireGenerationGate.AllowsAttackSplashTarget(objectId));
    }

    [Fact]
    public void Attack_stale_primary_target_swings_without_miss_flag_or_wire_target()
    {
        ZoneWireGenerationGate.ResolveAttackPrimaryTargetPresentation(
            wireTargetId: 42,
            damage: 250,
            flags: 0x80,
            targetCurrent: false,
            out int applyTargetId,
            out int damage,
            out int flags);
        Assert.Equal(0, applyTargetId);
        Assert.Equal(0, damage);
        Assert.Equal(0, flags & 0x80);
    }
}