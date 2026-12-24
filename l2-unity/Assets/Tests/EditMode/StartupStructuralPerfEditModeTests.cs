using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class StartupStructuralPerfEditModeTests
{
    ItemTable _previousItems;

    [SetUp]
    public void SetUp()
    {
        _previousItems = TablePacketServices.Items;
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.OverrideItemsForEditModeTests(_previousItems);
    }

    [Test]
    public void LobbyRoster_collector_includes_default_naked_armor_and_weapons()
    {
        var items = new ItemTable();
        items.Initialize();
        TablePacketServices.Bind(items: items);

        var roster = new List<LobbyCharacter>
        {
            MakeCharacter(1, chest: 0, weapon: 6),
        };

        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.Collect(roster);
        Assert.Greater(plan.Armors.Count, 0, "empty chest should pull default naked armor");
        Assert.Greater(plan.SpawnRaces.Count, 0);
        Assert.AreEqual(1, plan.Appearances.Count);
    }

    [UnityTest]
    public IEnumerator LoginStartupRunner_RunChunks_unwraps_nested_background_host()
    {
        string path = WriteTempTable("nested-probe\t1\tWalk\t12\t24\t0\t0.5");
        bool published = false;
        var chunks = new List<LoginStartupRunner.WorkChunk>
        {
            new LoginStartupRunner.WorkChunk(
                "nested-probe",
                () => NestedProbeCoroutine(path, () => published = true)),
        };

        yield return LoginStartupRunner.RunChunks(chunks, 1000f);
        Assert.IsTrue(published);
    }

    [Test]
    public void LoginStartupRunner_ExecuteChunksSynchronously_unwraps_nested_background_host()
    {
        string path = WriteTempTable("nested-sync\t1\tRun\t10\t24\t0\t0.4");
        bool published = false;
        var chunks = new List<LoginStartupRunner.WorkChunk>
        {
            new LoginStartupRunner.WorkChunk(
                "nested-sync",
                () => NestedProbeCoroutine(path, () => published = true)),
        };

        LoginStartupRunner.ExecuteChunksSynchronously(chunks);
        Assert.IsTrue(published);
    }

    static IEnumerator NestedProbeCoroutine(string filePath, System.Action onPublished)
    {
        int lines = 0;
        yield return BackgroundTableParseHost.RunSingleFile(
            filePath,
            text =>
            {
                if (string.IsNullOrEmpty(text))
                    return 0;
                return text.Split('\n').Length;
            },
            count => lines = count);
        Assert.Greater(lines, 0);
        onPublished?.Invoke();
    }

    [Test]
    public void Icon_negative_cache_distinguishes_not_ready_and_missing()
    {
        var icons = new IconManager();
        TablePacketServices.OverrideItemsForEditModeTests(null);
        Assert.AreEqual(
            IconManager.IconOnDemandResult.NotReady,
            icons.ResolveIconOnDemandForTests(100, out _));
        Assert.IsFalse(icons.IsIconNegativelyCachedForTests(100));

        var items = new ItemTable();
        items.Initialize();
        TablePacketServices.OverrideItemsForEditModeTests(items);
        Assert.Throws<InterludeDataMissingException>(() => icons.GetIcon(9999991));
        Assert.IsTrue(icons.IsIconNegativelyCachedForTests(9999991));

        icons.Initialize();
        Assert.IsFalse(icons.IsIconNegativelyCachedForTests(9999991));
    }

    [UnityTest]
    public IEnumerator AnimTween_background_parse_matches_sync_values()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/AnimTween.txt");
        Assume.That(File.Exists(path), "AnimTween table missing in workspace");

        var sync = new AnimTweenTable();
        sync.Initialize();
        var async = new AnimTweenTable();
        yield return async.InitializeAsync();

        Assert.AreEqual(sync.MeshSequenceCountForTests, async.MeshSequenceCountForTests);
        float? syncTween = sync.MeshSequenceTweenForTests("Fighter", "Walk");
        float? asyncTween = async.MeshSequenceTweenForTests("Fighter", "Walk");
        Assert.AreEqual(syncTween, asyncTween);
    }

    [UnityTest]
    public IEnumerator Lobby_preload_honors_cancellation_mid_flight()
    {
        var session = new VersionedWorkSession();
        int generation = session.BeginNext();
        var plan = new LobbyRosterAssetPlan();
        for (int i = 0; i < 32; i++)
            plan.WeaponModelKeys.Add("Missing.Package" + i);

        ModelTable models = TablePacketServices.Models ?? new ModelTable();
        IEnumerator preload = models.PreloadLobbyRosterAssetsAsync(
            plan,
            session.Token,
            () => session.IsCurrent(generation),
            maxConcurrentLoads: 4);

        yield return preload.MoveNext();
        session.Cancel();
        while (preload.MoveNext())
        {
        }

        Assert.IsTrue(session.Token.IsCancellationRequested);
    }

    static string WriteTempTable(string firstLine)
    {
        string dir = Path.Combine(Application.temporaryCachePath, "startup-tests");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "table-" + Path.GetRandomFileName() + ".txt");
        File.WriteAllText(path, firstLine + "\n", Encoding.UTF8);
        return path;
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
            Face = 0,
            HairStyle = 0,
            HairColor = 0,
            WeaponItemId = weapon,
            Paperdoll = new int[NetPaperdoll.Count],
        };
        if (chest > 0)
            character.Paperdoll[NetPaperdoll.Chest] = chest;
        if (weapon > 0)
            character.Paperdoll[NetPaperdoll.RightHand] = weapon;
        return character;
    }
}