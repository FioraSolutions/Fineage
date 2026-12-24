using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

public partial class ModelTable : AbstractCache
{
    int _lobbyPreloadResourceLoadsStarted;
    int _lobbyPreloadWeaponWarms;

    public void EnsureLobbyEquipmentDictionaries()
    {
        if (_armors == null)
            _armors = new Dictionary<string, L2Armor>(StringComparer.Ordinal);
        if (_weapons == null)
            _weapons = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    }

    public void EnsureArmorEntry(Armor armor, CharacterRaceAnimation race)
    {
        if (armor?.Armorgrp == null)
            return;
        if (TablePacketServices.Items == null)
            return;
        if (!_readyArmor.Add((armor.Id, race)))
            return;
        WarmLobbyArmorForRequirement(new LobbyRosterArmorRequirement(armor.Id, race));
    }

    public void WarmLobbyArmorForRequirement(LobbyRosterArmorRequirement requirement)
    {
        EnsureLobbyEquipmentDictionaries();
        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return;

        Armor armor = items.GetArmor(requirement.ItemId);
        if (armor?.Armorgrp == null)
            return;

        Armorgrp grp = armor.Armorgrp;
        int raceIndex = (byte)requirement.Race;
        if (raceIndex < 0 || grp.FirstModel == null || raceIndex >= grp.FirstModel.Length)
            return;

        string model = grp.FirstModel[raceIndex];
        if (string.IsNullOrEmpty(model))
            return;

        List<string> extraModels = grp.AllModels != null && raceIndex >= 0 && raceIndex < grp.AllModels.Count
            ? grp.AllModels[raceIndex]
            : null;

        L2Armor l2Armor = GetOrCreateArmor(model, extraModels);
        if (l2Armor == null || l2Armor.baseModel == null)
            return;

        int materialCount = 0;
        AddArmorMaterials(grp, raceIndex, l2Armor, ref materialCount);
    }

    public void WarmLobbyWeaponModel(string modelKey)
    {
        if (string.IsNullOrEmpty(modelKey))
            return;
        EnsureLobbyEquipmentDictionaries();
        if (_weapons.TryGetValue(modelKey, out GameObject cached) && cached != null)
            return;
        _lobbyPreloadWeaponWarms++;
        GameObject go = LoadWeaponModel(modelKey);
        if (go != null)
            _weapons[modelKey] = go;
    }

    public IEnumerator PreloadLobbyRosterAssetsAsync(
        LobbyRosterAssetPlan plan,
        CancellationToken cancelToken,
        Func<bool> stillCurrent,
        int maxConcurrentLoads = 8,
        float maxMillisecondsPerFrame = LobbyRosterBatchRevealCoordinator.DefaultSpawnFrameBudgetMs)
    {
        if (plan == null)
            yield break;

        EnsureLobbyEquipmentDictionaries();
        var retain = new List<UnityEngine.Object>();
        var frameBudget = Stopwatch.StartNew();
        try
        {
            List<LobbyRosterPreloadScheduler.ResourceLoadEntry> loadEntries =
                LobbyRosterPreloadScheduler.BuildDeduplicatedLoadQueue(plan);
            yield return RunBoundedResourceLoads(
                loadEntries,
                retain,
                cancelToken,
                stillCurrent,
                maxConcurrentLoads,
                maxMillisecondsPerFrame,
                frameBudget);

            List<LobbyRosterPreloadScheduler.WarmOperation> warmOps =
                LobbyRosterPreloadScheduler.BuildWarmOperationOrder(plan);
            for (int i = 0; i < warmOps.Count; i++)
            {
                if (ShouldAbortPreload(cancelToken, stillCurrent))
                    yield break;

                LobbyRosterPreloadScheduler.WarmOperation warm = warmOps[i];
                try
                {
                    switch (warm.Kind)
                    {
                        case LobbyRosterPreloadScheduler.WarmKind.ArmorRequirement:
                            if (warm.ArmorIndex >= 0 && warm.ArmorIndex < plan.Armors.Count)
                                WarmLobbyArmorForRequirement(plan.Armors[warm.ArmorIndex]);
                            break;
                        case LobbyRosterPreloadScheduler.WarmKind.WeaponModel:
                            WarmLobbyWeaponModel(warm.WeaponModelKey);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }

                if (frameBudget.Elapsed.TotalMilliseconds >= maxMillisecondsPerFrame)
                {
                    yield return null;
                    frameBudget.Restart();
                }
            }
        }
        finally
        {
            retain.Clear();
        }
    }

    static bool ShouldAbortPreload(CancellationToken cancelToken, Func<bool> stillCurrent) =>
        cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent());

    IEnumerator RunBoundedResourceLoads(
        List<LobbyRosterPreloadScheduler.ResourceLoadEntry> loadEntries,
        List<UnityEngine.Object> retain,
        CancellationToken cancelToken,
        Func<bool> stillCurrent,
        int maxConcurrent,
        float maxMillisecondsPerFrame,
        Stopwatch frameBudget)
    {
        if (loadEntries == null || loadEntries.Count == 0)
            yield break;

        int nextIndex = 0;
        var inFlight = new List<TrackedResourceLoad>();
        while (nextIndex < loadEntries.Count || inFlight.Count > 0)
        {
            if (ShouldAbortPreload(cancelToken, stillCurrent))
                yield break;

            while (inFlight.Count < maxConcurrent && nextIndex < loadEntries.Count)
            {
                TrackedResourceLoad tracked = BeginTrackedLoad(loadEntries[nextIndex]);
                nextIndex++;
                if (tracked?.Request != null)
                {
                    _lobbyPreloadResourceLoadsStarted++;
                    inFlight.Add(tracked);
                }
            }

            for (int i = inFlight.Count - 1; i >= 0; i--)
            {
                TrackedResourceLoad tracked = inFlight[i];
                if (tracked?.Entry == null)
                {
                    inFlight.RemoveAt(i);
                    continue;
                }

                ResourceRequest request = tracked.Request;
                if (request == null)
                {
                    if (!AdvanceTrackedLoadPath(tracked))
                    {
                        Debug.LogWarning("[ModelTable] lobby preload missed: " + tracked.Entry.Key);
                        inFlight.RemoveAt(i);
                    }

                    continue;
                }

                if (!request.isDone)
                    continue;

                if (request.asset != null)
                {
                    retain.Add(request.asset);
                    inFlight.RemoveAt(i);
                    continue;
                }

                if (!AdvanceTrackedLoadPath(tracked))
                {
                    Debug.LogWarning("[ModelTable] lobby preload missed: " + tracked.Entry.Key);
                    inFlight.RemoveAt(i);
                }
            }

            if (inFlight.Count == 0)
                continue;

            bool waitForAsync = false;
            for (int i = 0; i < inFlight.Count; i++)
            {
                ResourceRequest request = inFlight[i]?.Request;
                if (request != null && !request.isDone)
                {
                    waitForAsync = true;
                    break;
                }
            }

            if (!waitForAsync && frameBudget.Elapsed.TotalMilliseconds < maxMillisecondsPerFrame)
                continue;

            yield return null;
            frameBudget.Restart();
        }
    }

    sealed class TrackedResourceLoad
    {
        public LobbyRosterPreloadScheduler.ResourceLoadEntry Entry;
        public int PathIndex;
        public ResourceRequest Request;
    }

    static bool AdvanceTrackedLoadPath(TrackedResourceLoad tracked)
    {
        if (tracked?.Entry?.Paths == null)
            return false;

        int nextPath = tracked.PathIndex + 1;
        while (nextPath < tracked.Entry.Paths.Count)
        {
            tracked.PathIndex = nextPath;
            tracked.Request = StartResourceLoadAt(tracked.Entry.LoadKind, tracked.Entry.Paths[nextPath]);
            if (tracked.Request != null)
                return true;
            nextPath++;
        }

        tracked.Request = null;
        return false;
    }

    static TrackedResourceLoad BeginTrackedLoad(LobbyRosterPreloadScheduler.ResourceLoadEntry entry)
    {
        if (entry?.Paths == null || entry.Paths.Count == 0)
            return null;

        var tracked = new TrackedResourceLoad { Entry = entry, PathIndex = 0 };
        tracked.Request = StartResourceLoadAt(entry.LoadKind, entry.Paths[0]);
        return tracked.Request == null ? null : tracked;
    }

    static ResourceRequest StartResourceLoadAt(
        LobbyRosterPreloadScheduler.ResourceLoadKind kind,
        string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        switch (kind)
        {
            case LobbyRosterPreloadScheduler.ResourceLoadKind.ArmorPrefab:
            case LobbyRosterPreloadScheduler.ResourceLoadKind.WeaponPrefab:
                return Resources.LoadAsync<GameObject>(path);
            case LobbyRosterPreloadScheduler.ResourceLoadKind.ArmorMaterial:
                return Resources.LoadAsync<Material>(path);
            case LobbyRosterPreloadScheduler.ResourceLoadKind.AnimationClip:
                return Resources.LoadAsync<AnimationClip>(path);
            case LobbyRosterPreloadScheduler.ResourceLoadKind.AnimatorController:
                return Resources.LoadAsync<RuntimeAnimatorController>(path);
            default:
                return null;
        }
    }

    internal static string ArmorModelResourcesPath(string model)
    {
        if (string.IsNullOrEmpty(model) ||
            string.Equals(model, "None", StringComparison.OrdinalIgnoreCase))
            return null;

        string[] folderFile = model.Split(".");
        if (folderFile.Length < 2)
            return null;
        return $"Data/Animations/{folderFile[0]}/{folderFile[1]}";
    }
}