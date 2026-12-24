using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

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
        int maxConcurrentLoads = 4,
        int maxWarmPerFrame = 2)
    {
        if (plan == null)
            yield break;

        EnsureLobbyEquipmentDictionaries();
        var retain = new List<UnityEngine.Object>();
        try
        {
            var loadEntries = BuildOrderedLoadQueue(plan);
            yield return RunBoundedResourceLoads(
                loadEntries,
                retain,
                cancelToken,
                stillCurrent,
                maxConcurrentLoads);

            int warmedThisFrame = 0;
            for (int i = 0; i < plan.Armors.Count; i++)
            {
                if (ShouldAbortPreload(cancelToken, stillCurrent))
                    yield break;
                WarmLobbyArmorForRequirement(plan.Armors[i]);
                warmedThisFrame++;
                if (warmedThisFrame >= maxWarmPerFrame)
                {
                    warmedThisFrame = 0;
                    yield return null;
                }
            }

            warmedThisFrame = 0;
            foreach (string modelKey in plan.WeaponModelKeys)
            {
                if (ShouldAbortPreload(cancelToken, stillCurrent))
                    yield break;
                WarmLobbyWeaponModel(modelKey);
                warmedThisFrame++;
                if (warmedThisFrame >= maxWarmPerFrame)
                {
                    warmedThisFrame = 0;
                    yield return null;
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

    enum LobbyResourceLoadKind
    {
        ArmorPrefab,
        WeaponPrefab,
        ArmorMaterial,
    }

    sealed class LobbyResourceLoadEntry
    {
        public LobbyResourceLoadKind LoadKind;
        public string Key;
        public List<string> Paths;
    }

    static List<LobbyResourceLoadEntry> BuildOrderedLoadQueue(LobbyRosterAssetPlan plan)
    {
        var list = new List<LobbyResourceLoadEntry>();
        if (plan == null)
            return list;

        for (int i = 0; i < plan.Armors.Count; i++)
            AppendArmorRequirementLoads(list, plan.Armors[i]);

        foreach (string weapon in plan.WeaponModelKeys)
            AddUniqueEntry(list, LobbyResourceLoadKind.WeaponPrefab, weapon, CollectWeaponPaths(weapon));

        foreach (string texture in plan.ArmorMaterialTextureKeys)
            AddUniqueEntry(
                list,
                LobbyResourceLoadKind.ArmorMaterial,
                texture,
                CollectArmorMaterialPaths(texture));

        return list;
    }

    static void AppendArmorRequirementLoads(
        List<LobbyResourceLoadEntry> list,
        LobbyRosterArmorRequirement req)
    {
        ItemTable items = TablePacketServices.Items;
        Armor armor = items?.GetArmor(req.ItemId);
        if (armor?.Armorgrp == null)
            return;

        Armorgrp grp = armor.Armorgrp;
        int raceIndex = (byte)req.Race;
        if (raceIndex < 0 || grp.FirstModel == null || raceIndex >= grp.FirstModel.Length)
            return;

        AddArmorModelLoad(list, grp.FirstModel[raceIndex]);
        if (grp.AllModels != null && raceIndex >= 0 && raceIndex < grp.AllModels.Count)
        {
            List<string> models = grp.AllModels[raceIndex];
            if (models != null)
            {
                for (int m = 0; m < models.Count; m++)
                    AddArmorModelLoad(list, models[m]);
            }
        }
    }

    static void AddArmorModelLoad(List<LobbyResourceLoadEntry> list, string model)
    {
        string path = ArmorModelResourcesPath(model);
        if (path == null)
            return;
        AddUniqueEntry(list, LobbyResourceLoadKind.ArmorPrefab, path, new List<string> { path });
    }

    static List<string> CollectWeaponPaths(string modelKey)
    {
        var paths = new List<string>();
        foreach (string path in EnumerateUkxPrefabResourcePaths(modelKey))
            paths.Add(path);
        return paths;
    }

    static List<string> CollectArmorMaterialPaths(string texture)
    {
        var paths = new List<string>();
        foreach (string path in AbstractGetCache.EnumerateArmorMaterialResourcePaths(texture))
            paths.Add(path);
        return paths;
    }

    static void AddUniqueEntry(
        List<LobbyResourceLoadEntry> list,
        LobbyResourceLoadKind kind,
        string key,
        List<string> paths)
    {
        if (string.IsNullOrEmpty(key) || paths == null || paths.Count == 0)
            return;

        for (int i = 0; i < list.Count; i++)
        {
            LobbyResourceLoadEntry existing = list[i];
            if (existing.LoadKind == kind
                && string.Equals(existing.Key, key, StringComparison.Ordinal))
                return;
        }

        list.Add(new LobbyResourceLoadEntry
        {
            LoadKind = kind,
            Key = key,
            Paths = paths,
        });
    }

    IEnumerator RunBoundedResourceLoads(
        List<LobbyResourceLoadEntry> loadEntries,
        List<UnityEngine.Object> retain,
        CancellationToken cancelToken,
        Func<bool> stillCurrent,
        int maxConcurrent)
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
                ResourceRequest request = tracked?.Request;
                if (request == null || !request.isDone)
                    continue;

                if (request.asset != null)
                {
                    retain.Add(request.asset);
                    inFlight.RemoveAt(i);
                    continue;
                }

                int nextPath = tracked.PathIndex + 1;
                if (nextPath < tracked.Entry.Paths.Count)
                {
                    tracked.PathIndex = nextPath;
                    tracked.Request = StartResourceLoadAt(
                        tracked.Entry.LoadKind,
                        tracked.Entry.Paths[nextPath]);
                    continue;
                }

                Debug.LogWarning("[ModelTable] lobby preload missed: " + tracked.Entry.Key);
                inFlight.RemoveAt(i);
            }

            if (inFlight.Count > 0)
                yield return null;
        }
    }

    sealed class TrackedResourceLoad
    {
        public LobbyResourceLoadEntry Entry;
        public int PathIndex;
        public ResourceRequest Request;
    }

    static TrackedResourceLoad BeginTrackedLoad(LobbyResourceLoadEntry entry)
    {
        if (entry?.Paths == null || entry.Paths.Count == 0)
            return null;

        var tracked = new TrackedResourceLoad { Entry = entry, PathIndex = 0 };
        tracked.Request = StartResourceLoadAt(entry.LoadKind, entry.Paths[0]);
        return tracked.Request == null ? null : tracked;
    }

    static ResourceRequest StartResourceLoadAt(LobbyResourceLoadKind kind, string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        switch (kind)
        {
            case LobbyResourceLoadKind.ArmorPrefab:
            case LobbyResourceLoadKind.WeaponPrefab:
                return Resources.LoadAsync<GameObject>(path);
            case LobbyResourceLoadKind.ArmorMaterial:
                return Resources.LoadAsync<Material>(path);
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