using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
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

        try
        {
            EnsureWired();
            TablePacketServices.SysStrings.Initialize();
            TablePacketServices.SystemMessages.Initialize();
            _loginEntryLoaded = true;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            LoginPresentationGate.MarkStartupFailed("[login-entry] " + ex.Message);
        }
    }

    public IEnumerator LoadAccountLobbyPhaseFramed(float maxMillisecondsPerFrame)
    {
        if (_accountLobbyLoaded || LoginPresentationGate.HasStartupFailed)
            yield break;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildAccountLobbyChunks();
        yield return LoginStartupRunner.RunChunks(chunks, maxMillisecondsPerFrame);
        if (!LoginPresentationGate.HasStartupFailed)
            _accountLobbyLoaded = true;
    }

    public IEnumerator LoadWorldPhaseFramed(float maxMillisecondsPerFrame)
    {
        if (_worldLoaded || LoginPresentationGate.HasStartupFailed)
            yield break;

        EnsureWired();
        List<LoginStartupRunner.WorkChunk> chunks = BuildWorldChunks();
        yield return LoginStartupRunner.RunChunks(chunks, maxMillisecondsPerFrame);
        if (!LoginPresentationGate.HasStartupFailed)
            _worldLoaded = true;
    }

    public IEnumerator LoadAllPhasesFramed(float maxMillisecondsPerFrame)
    {
        LoadLoginEntryPhase();
        if (LoginPresentationGate.HasStartupFailed)
            yield break;
        yield return LoadAccountLobbyPhaseFramed(maxMillisecondsPerFrame);
        if (LoginPresentationGate.HasStartupFailed)
            yield break;
        yield return LoadWorldPhaseFramed(maxMillisecondsPerFrame);
    }

    public void LoadTables()
    {
        LoadLoginEntryPhase();
        if (LoginPresentationGate.HasStartupFailed)
            return;
        LoadAccountLobbyPhaseSync();
        if (LoginPresentationGate.HasStartupFailed)
            return;
        LoadWorldPhaseSync();
    }

    void EnsureWired()
    {
        if (_wired)
            return;
        WireTablePacketServices();
        IconPacketServices.Bind(icons: _icons);
        _wired = true;
    }

    void LoadAccountLobbyPhaseSync()
    {
        if (_accountLobbyLoaded || LoginPresentationGate.HasStartupFailed)
            return;

        EnsureWired();
        LoginStartupRunner.ExecuteChunksSynchronously(BuildAccountLobbyChunks());
        if (!LoginPresentationGate.HasStartupFailed)
            _accountLobbyLoaded = true;
    }

    void LoadWorldPhaseSync()
    {
        if (_worldLoaded || LoginPresentationGate.HasStartupFailed)
            return;

        EnsureWired();
        LoginStartupRunner.ExecuteChunksSynchronously(BuildWorldChunks());
        if (!LoginPresentationGate.HasStartupFailed)
            _worldLoaded = true;
    }

    List<LoginStartupRunner.WorkChunk> BuildAccountLobbyChunks()
    {
        ItemTable items = _items;
        IconManager icons = _icons;
        ModelTable models = _models;
        var list = new List<LoginStartupRunner.WorkChunk>(14);
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.ItemsInitialize,
            () => items.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.ItemNamesInitialize,
            () => TablePacketServices.ItemNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.ArmorGrpsInitialize,
            () => TablePacketServices.ArmorGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.EtcItemGrpsInitialize,
            () => TablePacketServices.EtcItemGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.WeaponGrpsInitialize,
            () => TablePacketServices.WeaponGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.ItemsCacheItems,
            () => items.CacheItems()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "actionNames.Initialize",
            () => TablePacketServices.ActionNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "animLengths.Initialize",
            () => TablePacketServices.AnimLengths.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "logonGrps.Initialize",
            () => TablePacketServices.LogonGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.InitializeCharacterSpawnTables",
            () => models.InitializeCharacterSpawnTables()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.InitializeLobbyEquipmentCaches",
            () => models.InitializeLobbyEquipmentCaches()));
        list.Add(new LoginStartupRunner.WorkChunk("icons.Initialize", () => icons.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.CacheInterfaceIcons",
            () => icons.CacheInterfaceIcons()));
        return list;
    }

    List<LoginStartupRunner.WorkChunk> BuildWorldChunks()
    {
        IconManager icons = _icons;
        ModelTable models = _models;
        NpcDecoEffectsTable decoEffects = _npcDecoEffects;
        var list = new List<LoginStartupRunner.WorkChunk>(28);
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.NpcDecoEffectsInitialize,
            () => decoEffects.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.NpcGrpsInitialize,
            () => TablePacketServices.NpcGrps.Initialize(decoEffects)));
        list.Add(new LoginStartupRunner.WorkChunk(
            "questNames.Initialize",
            () => TablePacketServices.QuestNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "recipes.Initialize",
            () => TablePacketServices.Recipes.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "npcNames.Initialize",
            () => TablePacketServices.NpcNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "skillNames.Initialize",
            () => TablePacketServices.SkillNames.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "skillGrps.Initialize",
            () => TablePacketServices.SkillGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "mobSkillAnimGrps.Initialize",
            () => TablePacketServices.MobSkillAnimGrps.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "animTweens.Initialize",
            () => TablePacketServices.AnimTweens.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "skillAnimDatabase.InitializeSpAtkCatalog",
            () => SkillAnimationDatabase.InitializeSpAtkCatalog(new ResourcesAnimationClipLoader())));
        list.Add(new LoginStartupRunner.WorkChunk(
            LoginStartupChunkIds.SkillAnimInitialize,
            () => SkillAnimationDatabase.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "enterEvents.Initialize",
            () => TablePacketServices.EnterEvents.Initialize()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.CacheDeferredEtcItems",
            () => models.CacheDeferredEtcItems()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "models.CacheDeferredNpcs",
            () => models.CacheDeferredNpcs()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.CacheWeaponItemIcons",
            () => icons.CacheWeaponItemIcons()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.CacheArmorItemIcons",
            () => icons.CacheArmorItemIcons()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.CacheEtcItemIcons",
            () => icons.CacheEtcItemIcons()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.LoadOtherArmorIconArrays",
            () => icons.LoadOtherArmorIconArrays()));
        list.Add(new LoginStartupRunner.WorkChunk(
            "icons.LoadCoolTimeIcons",
            () => icons.LoadCoolTimeIcons()));
        return list;
    }
}