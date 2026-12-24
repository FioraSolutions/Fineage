using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class StartupStructuralPerfEditModeTests
{
    [Test]
    public void LobbyRoster_collector_returns_plan_for_roster_rows()
    {
        var roster = new List<LobbyCharacter>
        {
            MakeCharacter(1, chest: 100, weapon: 200),
            MakeCharacter(2, chest: 100, weapon: 201),
        };

        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.Collect(roster);
        Assert.IsNotNull(plan);
        Assert.IsNotNull(plan.Armors);
        Assert.IsNotNull(plan.WeaponModelKeys);
        Assert.LessOrEqual(plan.Armors.Count, 2);
    }

    [Test]
    public void VersionedWorkSession_cancel_stops_roster_preload_cooperation()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        session.Cancel();
        Assert.IsFalse(session.IsCurrent(generation));
        Assert.IsTrue(session.Token.IsCancellationRequested);
    }

    [Test]
    public void Icon_negative_cache_rethrows_without_reload()
    {
        var icons = new IconManager();
        Assert.Throws<InterludeDataMissingException>(() => icons.GetIcon(9999991));
        Assert.Throws<InterludeDataMissingException>(() => icons.GetIcon(9999991));
    }

    [UnityTest]
    public IEnumerator AnimTween_background_parse_matches_sync_initialize()
    {
        var sync = new AnimTweenTable();
        sync.Initialize();
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/AnimTween.txt");
        Assume.That(File.Exists(path), "AnimTween table missing in workspace");

        var async = new AnimTweenTable();
        yield return async.InitializeAsync();

        Assert.AreEqual(sync.MeshSequenceCountForTests, async.MeshSequenceCountForTests);
    }

    static LobbyCharacter MakeCharacter(int id, int chest = 0, int weapon = 0)
    {
        var character = new LobbyCharacter
        {
            Id = id,
            Slot = id,
            ClassId = 0,
            Race = (int)CharacterRace.Human,
            Sex = 0,
            WeaponItemId = weapon,
        };
        if (chest > 0)
        {
            character.Paperdoll = new int[NetPaperdoll.Count];
            character.Paperdoll[NetPaperdoll.Chest] = chest;
        }

        if (weapon > 0)
            character.Paperdoll[NetPaperdoll.RightHand] = weapon;
        return character;
    }
}