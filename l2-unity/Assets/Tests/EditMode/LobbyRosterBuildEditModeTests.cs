using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class LobbyRosterBuildEditModeTests
{
    [Test]
    public void VersionedWorkSession_new_generation_cancels_previous_token()
    {
        var session = new VersionedWorkSession();
        int first = session.BeginNext();
        var firstToken = session.Token;
        Assert.IsFalse(firstToken.IsCancellationRequested);

        int second = session.BeginNext();
        Assert.Greater(second, first);
        Assert.IsTrue(firstToken.IsCancellationRequested);
        Assert.IsFalse(session.IsCurrent(first));
        Assert.IsTrue(session.IsCurrent(second));
    }

    [Test]
    public void VersionedWorkSession_cancel_invalidates_active_generation()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        session.Cancel();
        Assert.IsFalse(session.IsCurrent(generation));
    }

    [Test]
    public void Pawn_list_prep_handles_null_on_first_roster()
    {
        List<GameObject> list = LobbyRosterPawnListPrep.EnsurePawnList(null);
        Assert.IsNotNull(list);
        Assert.AreEqual(0, list.Count);
        list.Add(new GameObject("slot"));
        Assert.AreEqual(1, LobbyRosterPawnListPrep.EnsurePawnList(list).Count);
        Object.DestroyImmediate(list[0]);
    }

    [Test]
    public void Empty_roster_planner_does_not_touch_needs_buffer_index_zero()
    {
        var needs = new bool[LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots];
        needs[0] = true;
        var order = new List<int>();
        LobbyRosterVisualRebuildPlanner.Plan(
            rosterCount: 0,
            previousFingerprints: null,
            roster: new List<LobbyCharacter>(),
            existingPawns: null,
            needs,
            order,
            preferredIndex: 0);
        Assert.AreEqual(0, order.Count);
        Assert.IsTrue(needs[0], "slotCount 0 must return before writing needs flags");
    }

    [Test]
    public void Rebuild_planner_skips_unchanged_slot_and_orders_preferred_first()
    {
        LobbyCharacter unchanged = SampleCharacter(id: 10, chest: 100);
        LobbyCharacter changed = SampleCharacter(id: 11, chest: 101);
        var roster = new List<LobbyCharacter> { unchanged, changed };
        var fingerprints = new List<ulong>
        {
            LobbyRosterAppearanceFingerprint.Compute(unchanged),
            0
        };
        var existing = new List<GameObject>
        {
            new GameObject("pawn-0"),
            null
        };

        var needs = new bool[2];
        var order = new List<int>();
        try
        {
            LobbyRosterVisualRebuildPlanner.Plan(
                roster.Count,
                fingerprints,
                roster,
                existing,
                needs,
                order,
                preferredIndex: 1);

            Assert.IsFalse(needs[0], "unchanged appearance with live pawn should not rebuild");
            Assert.IsTrue(needs[1], "missing pawn should rebuild");
            Assert.AreEqual(1, order.Count);
            Assert.AreEqual(1, order[0], "preferred index should lead the staged build order");
        }
        finally
        {
            Object.DestroyImmediate(existing[0]);
        }
    }

    [Test]
    public void Appearance_fingerprint_changes_when_paperdoll_changes()
    {
        LobbyCharacter first = SampleCharacter(id: 5, chest: 10);
        LobbyCharacter second = SampleCharacter(id: 5, chest: 11);
        Assert.AreNotEqual(
            LobbyRosterAppearanceFingerprint.Compute(first),
            LobbyRosterAppearanceFingerprint.Compute(second));
    }

    static LobbyCharacter SampleCharacter(int id, int chest)
    {
        int[] paperdoll = new int[NetPaperdoll.Count];
        paperdoll[NetPaperdoll.Chest] = chest;
        return new LobbyCharacter
        {
            Id = id,
            ClassId = 0,
            Race = 0,
            Sex = 0,
            WeaponItemId = 0,
            WeaponEnchant = 0,
            Paperdoll = paperdoll
        };
    }
}