using System;
using System.Collections.Generic;

/// <summary>
/// Deduplicated lobby roster resource preload plan (async prefabs/materials + sync warm passes).
/// </summary>
public static class LobbyRosterPreloadScheduler
{
    public enum ResourceLoadKind
    {
        ArmorPrefab,
        WeaponPrefab,
        ArmorMaterial,
        AnimationClip,
        AnimatorController,
    }

    public sealed class ResourceLoadEntry
    {
        public ResourceLoadKind LoadKind;
        public string Key;
        public List<string> Paths;
    }

    public readonly struct WarmOperation
    {
        public WarmOperation(WarmKind kind, int armorIndex = -1, string weaponModelKey = null)
        {
            Kind = kind;
            ArmorIndex = armorIndex;
            WeaponModelKey = weaponModelKey;
        }

        public WarmKind Kind { get; }
        public int ArmorIndex { get; }
        public string WeaponModelKey { get; }
    }

    public enum WarmKind
    {
        ArmorRequirement,
        WeaponModel,
    }

    public static List<ResourceLoadEntry> BuildDeduplicatedLoadQueue(LobbyRosterAssetPlan plan)
    {
        var list = new List<ResourceLoadEntry>();
        if (plan == null)
            return list;

        for (int i = 0; i < plan.Armors.Count; i++)
            AppendArmorRequirementLoads(list, plan.Armors[i]);

        foreach (string weapon in plan.WeaponModelKeys)
            AddUniqueEntry(list, ResourceLoadKind.WeaponPrefab, weapon, CollectWeaponPaths(weapon));

        foreach (string texture in plan.ArmorMaterialTextureKeys)
            AddUniqueEntry(
                list,
                ResourceLoadKind.ArmorMaterial,
                texture,
                CollectArmorMaterialPaths(texture));

        for (int w = 0; w < plan.LobbyWaitClipLoads.Count; w++)
        {
            LobbyWaitClipPreloadEntry waitClip = plan.LobbyWaitClipLoads[w];
            if (waitClip == null
                || string.IsNullOrEmpty(waitClip.CacheKey)
                || waitClip.ResourcePathsWithoutExtension == null
                || waitClip.ResourcePathsWithoutExtension.Count == 0)
                continue;
            AddUniqueEntry(
                list,
                ResourceLoadKind.AnimationClip,
                waitClip.CacheKey,
                waitClip.ResourcePathsWithoutExtension);
        }

        for (int c = 0; c < plan.AnimatorControllerResourcePaths.Count; c++)
        {
            string controllerPath = plan.AnimatorControllerResourcePaths[c];
            if (string.IsNullOrEmpty(controllerPath))
                continue;
            AddUniqueEntry(
                list,
                ResourceLoadKind.AnimatorController,
                controllerPath,
                new List<string> { controllerPath });
        }

        return list;
    }

    public static List<WarmOperation> BuildWarmOperationOrder(LobbyRosterAssetPlan plan)
    {
        var ops = new List<WarmOperation>();
        if (plan == null)
            return ops;

        var armorSeen = new HashSet<(int itemId, CharacterRaceAnimation race)>();
        for (int i = 0; i < plan.Armors.Count; i++)
        {
            LobbyRosterArmorRequirement req = plan.Armors[i];
            if (!armorSeen.Add((req.ItemId, req.Race)))
                continue;
            ops.Add(new WarmOperation(WarmKind.ArmorRequirement, armorIndex: i));
        }

        foreach (string weaponKey in plan.WeaponModelKeys)
            ops.Add(new WarmOperation(WarmKind.WeaponModel, weaponModelKey: weaponKey));

        return ops;
    }

    static void AppendArmorRequirementLoads(
        List<ResourceLoadEntry> list,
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

    static void AddArmorModelLoad(List<ResourceLoadEntry> list, string model)
    {
        string path = ModelTable.ArmorModelResourcesPath(model);
        if (path == null)
            return;
        AddUniqueEntry(list, ResourceLoadKind.ArmorPrefab, path, new List<string> { path });
    }

    static List<string> CollectWeaponPaths(string modelKey)
    {
        var paths = new List<string>();
        foreach (string path in AbstractGetCache.EnumerateUkxPrefabResourcePaths(modelKey))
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
        List<ResourceLoadEntry> list,
        ResourceLoadKind kind,
        string key,
        List<string> paths)
    {
        if (string.IsNullOrEmpty(key) || paths == null || paths.Count == 0)
            return;

        for (int i = 0; i < list.Count; i++)
        {
            ResourceLoadEntry existing = list[i];
            if (existing.LoadKind == kind
                && string.Equals(existing.Key, key, StringComparison.Ordinal))
                return;
        }

        list.Add(new ResourceLoadEntry
        {
            LoadKind = kind,
            Key = key,
            Paths = paths,
        });
    }
}