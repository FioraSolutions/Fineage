using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

public partial class ModelTable : AbstractCache
{
    internal int LobbyPreloadResourceLoadsStartedForTests;
    internal int LobbyPreloadWeaponWarmsForTests;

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
        if (l2Armor == null)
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
        LobbyPreloadWeaponWarmsForTests++;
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
            var loadKeys = BuildOrderedLoadQueue(plan);
            yield return RunBoundedResourceLoads(
                loadKeys,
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

    struct ResourceLoadKey : IEquatable<ResourceLoadKey>
    {
        public enum Kind { ArmorPrefab, WeaponPrefab, ArmorMaterial }
        public Kind LoadKind;
        public string Key;

        public bool Equals(ResourceLoadKey other) =>
            LoadKind == other.LoadKind && string.Equals(Key, other.Key, StringComparison.Ordinal);
    }

    static List<ResourceLoadKey> BuildOrderedLoadQueue(LobbyRosterAssetPlan plan)
    {
        var list = new List<ResourceLoadKey>();
        if (plan == null)
            return list;

        for (int i = 0; i < plan.Armors.Count; i++)
            AppendArmorRequirementLoads(list, plan, plan.Armors[i]);

        foreach (string weapon in plan.WeaponModelKeys)
            AddUniqueLoad(list, ResourceLoadKey.Kind.WeaponPrefab, weapon);

        foreach (string texture in plan.ArmorMaterialTextureKeys)
        {
            foreach (string materialPath in AbstractGetCache.EnumerateArmorMaterialResourcePaths(texture))
                AddUniqueLoad(list, ResourceLoadKey.Kind.ArmorMaterial, materialPath);
        }

        return list;
    }

    static void AppendArmorRequirementLoads(
        List<ResourceLoadKey> list,
        LobbyRosterAssetPlan plan,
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

    static void AddArmorModelLoad(List<ResourceLoadKey> list, string model)
    {
        string path = ArmorModelResourcesPath(model);
        if (path != null)
            AddUniqueLoad(list, ResourceLoadKey.Kind.ArmorPrefab, path);
    }

    static void AddUniqueLoad(List<ResourceLoadKey> list, ResourceLoadKey.Kind kind, string key)
    {
        if (string.IsNullOrEmpty(key))
            return;
        var candidate = new ResourceLoadKey { LoadKind = kind, Key = key };
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Equals(candidate))
                return;
        }

        list.Add(candidate);
    }

    static IEnumerator RunBoundedResourceLoads(
        List<ResourceLoadKey> loadKeys,
        List<UnityEngine.Object> retain,
        CancellationToken cancelToken,
        Func<bool> stillCurrent,
        int maxConcurrent)
    {
        if (loadKeys == null || loadKeys.Count == 0)
            yield break;

        int nextIndex = 0;
        var inFlight = new List<TrackedResourceLoad>();
        while (nextIndex < loadKeys.Count || inFlight.Count > 0)
        {
            if (ShouldAbortPreload(cancelToken, stillCurrent))
                yield break;

            while (inFlight.Count < maxConcurrent && nextIndex < loadKeys.Count)
            {
                TrackedResourceLoad tracked = StartResourceLoad(loadKeys[nextIndex]);
                nextIndex++;
                if (tracked?.Request != null)
                {
                    LobbyPreloadResourceLoadsStartedForTests++;
                    inFlight.Add(tracked);
                }
            }

            for (int i = inFlight.Count - 1; i >= 0; i--)
            {
                TrackedResourceLoad tracked = inFlight[i];
                ResourceRequest request = tracked?.Request;
                if (request == null || request.isDone)
                {
                    if (request != null)
                    {
                        if (request.asset != null)
                            retain.Add(request.asset);
                        else if (!string.IsNullOrEmpty(tracked.ResourcesPath))
                        {
                            Debug.LogWarning(
                                "[ModelTable] lobby preload Resources.LoadAsync missed: "
                                + tracked.ResourcesPath);
                        }
                    }

                    inFlight.RemoveAt(i);
                }
            }

            if (inFlight.Count > 0)
                yield return null;
        }
    }

    sealed class TrackedResourceLoad
    {
        public ResourceRequest Request;
        public string ResourcesPath;
    }

    static TrackedResourceLoad StartResourceLoad(ResourceLoadKey loadKey)
    {
        switch (loadKey.LoadKind)
        {
            case ResourceLoadKey.Kind.ArmorPrefab:
                return Track(loadKey.Key, Resources.LoadAsync<GameObject>(loadKey.Key));
            case ResourceLoadKey.Kind.WeaponPrefab:
                string weaponPath = WeaponPrefabResourcesPath(loadKey.Key);
                return weaponPath == null
                    ? null
                    : Track(weaponPath, Resources.LoadAsync<GameObject>(weaponPath));
            case ResourceLoadKey.Kind.ArmorMaterial:
                return string.IsNullOrEmpty(loadKey.Key)
                    ? null
                    : Track(loadKey.Key, Resources.LoadAsync<Material>(loadKey.Key));
            default:
                return null;
        }
    }

    static TrackedResourceLoad Track(string path, ResourceRequest request)
    {
        if (request == null)
            return null;
        return new TrackedResourceLoad { Request = request, ResourcesPath = path };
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

    static string WeaponPrefabResourcesPath(string modelKey)
    {
        if (string.IsNullOrEmpty(modelKey))
            return null;
        string[] parts = modelKey.Split('.');
        if (parts.Length < 2)
            return null;
        return $"Data/Animations/{parts[0]}/{parts[1]}";
    }
}