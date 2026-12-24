using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class StartupStructuralPerfEditModeTests
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    ItemTable _previousItems;
    ModelTable _previousModels;

    [SetUp]
    public void SetUp()
    {
        _previousItems = TablePacketServices.Items;
        _previousModels = TablePacketServices.Models;
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.OverrideItemsForEditModeTests(_previousItems);
        TablePacketServices.RestoreModelsBinding(_previousModels);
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
        Assert.Greater(plan.WeaponModelKeys.Count, 0, "starter weapon id 6 should name weapon meshes");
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
        const string mesh = "br_bigrat_cap_anim";
        const string sequence = "Wait";
        float? syncTween = sync.MeshSequenceTweenForTests(mesh, sequence);
        float? asyncTween = async.MeshSequenceTweenForTests(mesh, sequence);
        Assert.IsNotNull(syncTween, "AnimTween reference row must exist in sync table");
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

        var models = new ModelTable();
        models.EnsureLobbyEquipmentDictionaries();
        TablePacketServices.Bind(models: models);

        IEnumerator preload = NestedCoroutineRunner.Flatten(models.PreloadLobbyRosterAssetsAsync(
            plan,
            session.Token,
            () => session.IsCurrent(generation),
            maxConcurrentLoads: 4));

        while (preload.MoveNext())
        {
            if (models.LobbyPreloadResourceLoadsStartedForTests > 0)
                break;
        }

        Assert.Greater(models.LobbyPreloadResourceLoadsStartedForTests, 0, "bounded load phase never started");
        session.Cancel();
        while (preload.MoveNext())
        {
        }

        Assert.Less(models.LobbyPreloadResourceLoadsStartedForTests, 32,
            "cancellation should stop scheduling every missing weapon load");
        Assert.AreEqual(0, models.LobbyPreloadWeaponWarmsForTests,
            "weapon warm pass must not run after a mid-preload cancel");
        Assert.IsTrue(session.Token.IsCancellationRequested);
    }

    [Test]
    public void EnsureArmorEntry_loads_materials_for_two_armors_sharing_a_model()
    {
        var armorgrpTable = new ArmorgrpTable();
        armorgrpTable.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        TablePacketServices.Bind(armorGrps: armorgrpTable, itemNames: itemNames);

        const int armorAId = 21;
        const int armorBId = 22;
        const CharacterRaceAnimation race = CharacterRaceAnimation.MFighter;
        int raceIndex = (byte)race;

        Armorgrp grpA = armorgrpTable.GetArmor(armorAId);
        Armorgrp grpB = armorgrpTable.GetArmor(armorBId);
        Assume.That(grpA, Is.Not.Null);
        Assume.That(grpB, Is.Not.Null);
        string sharedModel = grpA.FirstModel[raceIndex];
        Assume.That(sharedModel, Is.EqualTo(grpB.FirstModel[raceIndex]),
            "test expects Interlude rows 21/22 to share the MFighter mesh");
        string textureA = grpA.FirstTexture[raceIndex];
        string textureB = grpB.FirstTexture[raceIndex];
        Assume.That(textureA, Is.Not.EqualTo(textureB));

        var items = new ItemTable();
        var armors = (Dictionary<int, Armor>)typeof(ItemTable)
            .GetField("_armors", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(items);
        armors[armorAId] = new Armor(armorAId, itemNames.GetItemName(armorAId), grpA);
        armors[armorBId] = new Armor(armorBId, itemNames.GetItemName(armorBId), grpB);

        var models = new ModelTable();
        TablePacketServices.Bind(items: items, models: models);
        models.EnsureLobbyEquipmentDictionaries();

        LogAssert.ignoreFailingMessages = true;
        try
        {
            models.EnsureArmorEntry(armors[armorAId], race);
            models.EnsureArmorEntry(armors[armorBId], race);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        var l2Armors = (IDictionary)typeof(ModelTable)
            .GetField("_armors", Hidden)
            .GetValue(models);
        Assert.IsTrue(l2Armors.Contains(sharedModel));
        object entry = l2Armors[sharedModel];

        Type l2ArmorType = typeof(AbstractGetCache).GetNestedType("L2Armor", BindingFlags.NonPublic);
        var materials = (Dictionary<string, Material>)l2ArmorType
            .GetField("materials")
            .GetValue(entry);
        Assert.IsTrue(materials.ContainsKey(textureA),
            "first armor's texture must be present on the shared model entry");
        Assert.IsTrue(materials.ContainsKey(textureB),
            "second armor's texture must be present even when the mesh was already cached");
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