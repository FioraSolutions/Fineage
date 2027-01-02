using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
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
        TablePacketServices.RestoreItemsForEditModeTests(_previousItems);
        TablePacketServices.RestoreModelsBinding(_previousModels);
    }

    [Test]
    public void LobbyRoster_collector_includes_default_naked_armor_and_weapons()
    {
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        var armorGrps = new ArmorgrpTable();
        armorGrps.Initialize();
        var weaponGrps = new WeapongrpTable();
        weaponGrps.Initialize();
        var items = new ItemTable();
        items.Initialize();
        items.CacheItems();
        TablePacketServices.Bind(items: items, itemNames: itemNames, armorGrps: armorGrps, weaponGrps: weaponGrps);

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
            ResolveIconOnDemand(icons, 100, out _));
        Assert.IsFalse(IsIconNegativelyCached(icons, 100));

        var items = new ItemTable();
        items.Initialize();
        TablePacketServices.OverrideItemsForEditModeTests(items);
        Assert.Throws<InterludeDataMissingException>(() => icons.GetIcon(9999991));
        Assert.IsTrue(IsIconNegativelyCached(icons, 9999991));

        icons.Initialize();
        Assert.IsFalse(IsIconNegativelyCached(icons, 9999991));
    }

    [UnityTest]
    public IEnumerator Background_meta_tables_initialize_async_matches_sync_under_comma_decimal_culture()
    {
        string skillGrpPath = Path.Combine(
            Application.streamingAssetsPath,
            "Data/Meta/Skillgrp_Interlude.txt");
        Assume.That(File.Exists(skillGrpPath), "Meta tables missing in workspace");

        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
        try
        {
            var skillSync = new SkillgrpTable();
            skillSync.Initialize();
            var skillAsync = new SkillgrpTable();
            yield return skillAsync.InitializeAsync();
            AssertSkillgrpParity(skillSync, skillAsync);

            var skillNameSync = new SkillNameTable();
            skillNameSync.Initialize();
            var skillNameAsync = new SkillNameTable();
            yield return skillNameAsync.InitializeAsync();
            AssertSkillNameParity(skillNameSync, skillNameAsync);

            var deco = new NpcDecoEffectsTable();
            deco.Initialize();
            var npcSync = new NpcgrpTable();
            npcSync.Initialize(deco);
            var npcAsync = new NpcgrpTable();
            yield return npcAsync.InitializeAsync(deco);
            AssertNpcgrpParity(npcSync, npcAsync);

            var npcNameSync = new NpcNameTable();
            npcNameSync.Initialize();
            var npcNameAsync = new NpcNameTable();
            yield return npcNameAsync.InitializeAsync();
            AssertNpcNameParity(npcNameSync, npcNameAsync);

            var mobSync = new MobSkillAnimgrpTable();
            mobSync.Initialize();
            var mobAsync = new MobSkillAnimgrpTable();
            yield return mobAsync.InitializeAsync();
            AssertMobSkillAnimgrpParity(mobSync, mobAsync);

            var tweenSync = new AnimTweenTable();
            tweenSync.Initialize();
            var tweenAsync = new AnimTweenTable();
            yield return tweenAsync.InitializeAsync();
            AssertAnimTweenParity(tweenSync, tweenAsync);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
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

        Assert.AreEqual(sync.Count, async.Count);
        const string mesh = "br_bigrat_cap_anim";
        const string sequence = "Wait";
        Assert.IsTrue(sync.TryGetTween(mesh, sequence, out float syncTween),
            "AnimTween reference row must exist in sync table");
        Assert.IsTrue(async.TryGetTween(mesh, sequence, out float asyncTween));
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
            if (LobbyPreloadResourceLoadsStarted(models) > 0)
                break;
            yield return null;
        }

        Assert.Greater(LobbyPreloadResourceLoadsStarted(models), 0, "bounded load phase never started");
        CancellationToken token = session.Token;
        session.Cancel();
        while (preload.MoveNext())
            yield return null;

        Assert.Less(LobbyPreloadResourceLoadsStarted(models), 32,
            "cancellation should stop scheduling every missing weapon load");
        Assert.AreEqual(0, LobbyPreloadWeaponWarms(models),
            "weapon warm pass must not run after a mid-preload cancel");
        Assert.IsTrue(token.IsCancellationRequested);
    }

    [Test]
    public void EnsureArmorEntry_loads_materials_for_two_armors_sharing_a_model()
    {
        ReadTableBindings(out _, out ArmorgrpTable previousArmorGrps, out ItemNameTable previousItemNames);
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

        TablePacketServices.Bind(armorGrps: previousArmorGrps, itemNames: previousItemNames);
    }

    static void AssertSkillgrpParity(SkillgrpTable sync, SkillgrpTable async)
    {
        Assert.AreEqual(sync.Skills.Count, async.Skills.Count);
        Assert.AreEqual(CountNested(sync.Skills), CountNested(async.Skills));
        Assert.IsTrue(sync.Skills.TryGetValue(3, out Dictionary<int, Skillgrp> syncLevels));
        Assert.IsTrue(async.Skills.TryGetValue(3, out Dictionary<int, Skillgrp> asyncLevels));
        Assert.IsTrue(syncLevels.TryGetValue(1, out Skillgrp syncSkill));
        Assert.IsTrue(asyncLevels.TryGetValue(1, out Skillgrp asyncSkill));
        Assert.AreEqual(syncSkill.HitTime, asyncSkill.HitTime, 1e-6);
        Assert.AreEqual(syncSkill.CoolTime, asyncSkill.CoolTime, 1e-6);
    }

    static void AssertSkillNameParity(SkillNameTable sync, SkillNameTable async)
    {
        Assert.AreEqual(sync.Names.Count, async.Names.Count);
        Assert.AreEqual(CountNested(sync.Names), CountNested(async.Names));
    }

    static void AssertNpcgrpParity(NpcgrpTable sync, NpcgrpTable async)
    {
        Assert.AreEqual(sync.Npcgrps.Count, async.Npcgrps.Count);
        int sampleNpcId = 0;
        foreach (int npcId in sync.Npcgrps.Keys)
        {
            sampleNpcId = npcId;
            break;
        }

        Assert.Greater(sampleNpcId, 0);
        Npcgrp syncNpc = sync.Npcgrps[sampleNpcId];
        Npcgrp asyncNpc = async.Npcgrps[sampleNpcId];
        Assert.AreEqual(syncNpc.Speed, asyncNpc.Speed, 1e-4f);
        Assert.AreEqual(syncNpc.MaxHp, asyncNpc.MaxHp, 1e-4f);
    }

    static void AssertNpcNameParity(NpcNameTable sync, NpcNameTable async)
    {
        Assert.AreEqual(sync.NpcNames.Count, async.NpcNames.Count);
        foreach (KeyValuePair<int, NpcName> pair in sync.NpcNames)
        {
            Assert.IsTrue(async.NpcNames.TryGetValue(pair.Key, out NpcName asyncName));
            Assert.AreEqual(pair.Value.Name, asyncName.Name);
            Assert.AreEqual(pair.Value.Title, asyncName.Title);
        }
    }

    static void AssertMobSkillAnimgrpParity(MobSkillAnimgrpTable sync, MobSkillAnimgrpTable async)
    {
        var syncMap = MobSkillAnimSequences(sync);
        var asyncMap = MobSkillAnimSequences(async);
        Assert.AreEqual(syncMap.Count, asyncMap.Count);
        foreach (KeyValuePair<long, string> pair in syncMap)
        {
            Assert.IsTrue(asyncMap.TryGetValue(pair.Key, out string asyncSequence));
            Assert.AreEqual(pair.Value, asyncSequence);
        }
    }

    static void AssertAnimTweenParity(AnimTweenTable sync, AnimTweenTable async)
    {
        Assert.AreEqual(sync.Count, async.Count);
        const string mesh = "br_bigrat_cap_anim";
        const string sequence = "Wait";
        Assert.IsTrue(sync.TryGetTween(mesh, sequence, out float syncTween));
        Assert.IsTrue(async.TryGetTween(mesh, sequence, out float asyncTween));
        Assert.AreEqual(syncTween, asyncTween, 1e-6f);
    }

    static int CountNested<TValue>(Dictionary<int, Dictionary<int, TValue>> root)
    {
        int count = 0;
        foreach (KeyValuePair<int, Dictionary<int, TValue>> pair in root)
            count += pair.Value.Count;
        return count;
    }

    static Dictionary<long, string> MobSkillAnimSequences(MobSkillAnimgrpTable table) =>
        (Dictionary<long, string>)typeof(MobSkillAnimgrpTable)
            .GetField("_sequences", Hidden)
            .GetValue(table);

    static int LobbyPreloadResourceLoadsStarted(ModelTable models) =>
        ReadModelTableCounter(models, "_lobbyPreloadResourceLoadsStarted");

    static int LobbyPreloadWeaponWarms(ModelTable models) =>
        ReadModelTableCounter(models, "_lobbyPreloadWeaponWarms");

    static int ReadModelTableCounter(ModelTable models, string fieldName) =>
        (int)typeof(ModelTable).GetField(fieldName, Hidden).GetValue(models);

    static void ReadTableBindings(
        out ItemTable items,
        out ArmorgrpTable armorGrps,
        out ItemNameTable itemNames)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        Type services = typeof(TablePacketServices);
        items = (ItemTable)services.GetField("_items", flags).GetValue(null);
        armorGrps = (ArmorgrpTable)services.GetField("_armorGrps", flags).GetValue(null);
        itemNames = (ItemNameTable)services.GetField("_itemNames", flags).GetValue(null);
    }

    static IconManager.IconOnDemandResult ResolveIconOnDemand(IconManager icons, int id, out Texture2D icon)
    {
        var method = typeof(IconManager).GetMethod("ResolveIconOnDemand", Hidden);
        object[] args = { id, null };
        var result = (IconManager.IconOnDemandResult)method.Invoke(icons, args);
        icon = (Texture2D)args[1];
        return result;
    }

    static bool IsIconNegativelyCached(IconManager icons, int id)
    {
        var field = typeof(IconManager).GetField("_iconNegativeCache", Hidden);
        var set = (HashSet<int>)field.GetValue(icons);
        return set.Contains(id);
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