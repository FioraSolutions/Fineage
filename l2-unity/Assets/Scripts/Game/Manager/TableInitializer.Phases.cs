using System.Collections;
using System.Collections.Generic;
using VContainer;

public sealed partial class TableInitializer
{
    bool _wired;
    bool _loginEntryLoaded;
    bool _accountLobbyLoaded;
    bool _worldLoaded;

    public bool IsWorldPhaseComplete => _worldLoaded;

    public void LoadLoginEntryPhase()
    {
        if (_loginEntryLoaded)
            return;

        EnsureWired();
        TablePacketServices.SysStrings.Initialize();
        TablePacketServices.SystemMessages.Initialize();
        _loginEntryLoaded = true;
    }

    public IEnumerator LoadAccountLobbyPhaseFramed(float maxMillisecondsPerFrame)
    {
        if (_accountLobbyLoaded)
            yield break;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildAccountLobbyChunks();
        yield return LoginStartupRunner.RunChunks(chunks, maxMillisecondsPerFrame);
        _accountLobbyLoaded = true;
    }

    public IEnumerator LoadWorldPhaseFramed(float maxMillisecondsPerFrame)
    {
        if (_worldLoaded)
            yield break;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildWorldChunks();
        yield return LoginStartupRunner.RunChunks(chunks, maxMillisecondsPerFrame);
        _worldLoaded = true;
    }

    public void LoadTables()
    {
        LoadLoginEntryPhase();
        LoadAccountLobbyPhaseSync();
        LoadWorldPhaseSync();
    }

    void EnsureWired()
    {
        if (_wired)
            return;
        WireTablePacketServices();
        _wired = true;
    }

    void LoadAccountLobbyPhaseSync()
    {
        if (_accountLobbyLoaded)
            return;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildAccountLobbyChunks();
        for (int i = 0; i < chunks.Count; i++)
            chunks[i].Execute();
        _accountLobbyLoaded = true;
    }

    void LoadWorldPhaseSync()
    {
        if (_worldLoaded)
            return;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildWorldChunks();
        for (int i = 0; i < chunks.Count; i++)
            chunks[i].Execute();
        _worldLoaded = true;
    }

    List<LoginStartupRunner.WorkChunk> BuildAccountLobbyChunks()
    {
        ItemTable items = _items;
        IconManager icons = _icons;
        ModelTable models = _models;
        var list = new List<LoginStartupRunner.WorkChunk>(12);
        list.Add(new LoginStartupRunner.WorkChunk("items.Initialize", () => items.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("itemNames.Initialize", () => TablePacketServices.ItemNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("logonGrps.Initialize", () => TablePacketServices.LogonGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.InitializeCharacterSpawnTables",
            () => models.InitializeCharacterSpawnTables()));
        list.Add(new LoginStartupRunner.WorkChunk("actionNames.Initialize", () => TablePacketServices.ActionNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("animLengths.Initialize", () => TablePacketServices.AnimLengths.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("icons.Initialize", () => icons.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("icons.CacheInterfaceIcons", () => icons.CacheInterfaceIcons()));
        list.Add(new LoginStartupRunner.WorkChunk("skillAnimDatabase.Initialize", () => SkillAnimationDatabase.Initialize()));
        return list;
    }

    List<LoginStartupRunner.WorkChunk> BuildWorldChunks()
    {
        ItemTable items = _items;
        IconManager icons = _icons;
        ModelTable models = _models;
        NpcDecoEffectsTable decoEffects = _npcDecoEffects;
        var list = new List<LoginStartupRunner.WorkChunk>(24);
        list.Add(new LoginStartupRunner.WorkChunk("armorGrps.Initialize", () => TablePacketServices.ArmorGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("etcItemGrps.Initialize", () => TablePacketServices.EtcItemGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("weaponGrps.Initialize", () => TablePacketServices.WeaponGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("items.CacheItems", () => items.CacheItems()));
        list.Add(new LoginStartupRunner.WorkChunk("npcDecoEffects.Initialize", () => decoEffects.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "npcGrps.Initialize",
            () => TablePacketServices.NpcGrps.Initialize(decoEffects)));
        list.Add(new LoginStartupRunner.WorkChunk("questNames.Initialize", () => TablePacketServices.QuestNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("recipes.Initialize", () => TablePacketServices.Recipes.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("npcNames.Initialize", () => TablePacketServices.NpcNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("skillNames.Initialize", () => TablePacketServices.SkillNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("skillGrps.Initialize", () => TablePacketServices.SkillGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "mobSkillAnimGrps.Initialize",
            () => TablePacketServices.MobSkillAnimGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk("animTweens.Initialize", () => TablePacketServices.AnimTweens.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "skillAnimDatabase.InitializeSpAtkCatalog",
            () => SkillAnimationDatabase.InitializeSpAtkCatalog(new ResourcesAnimationClipLoader())));
        list.Add(new LoginStartupRunner.WorkChunk("enterEvents.Initialize", () => TablePacketServices.EnterEvents.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.InitializeWorldAssetCaches",
            () => models.InitializeWorldAssetCaches()));
        list.Add(new LoginStartupRunner.WorkChunk("icons.CacheIcons", () => icons.CacheIcons()));
        list.Add(new LoginStartupRunner.WorkChunk("icons.CacheOtherIcons", () => icons.CacheOtherIcons()));
        return list;
    }
}