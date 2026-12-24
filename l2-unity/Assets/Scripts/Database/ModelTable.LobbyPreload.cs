using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

public partial class ModelTable : AbstractCache
{
    public void EnsureLobbyEquipmentDictionaries()
    {
        if (_armors == null)
            _armors = new Dictionary<string, L2Armor>(StringComparer.Ordinal);
        if (_weapons == null)
            _weapons = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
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
        if (grp.BodyPart == ItemSlot.alldress)
            return;

        int raceIndex = (byte)requirement.Race;
        if (raceIndex < 0 || grp.FirstModel == null || raceIndex >= grp.FirstModel.Length)
            return;

        string model = grp.FirstModel[raceIndex];
        if (string.IsNullOrEmpty(model))
            return;

        L2Armor l2Armor = GetOrCreateArmor(model, grp.AllModels[raceIndex]);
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
        if (_weapons.ContainsKey(modelKey))
            return;
        GameObject go = LoadWeaponModel(modelKey);
        if (go != null)
            _weapons[modelKey] = go;
    }

    public IEnumerator PreloadLobbyRosterAssetsAsync(
        LobbyRosterAssetPlan plan,
        CancellationToken cancelToken,
        Func<bool> stillCurrent,
        int maxLoadsPerFrame = 2)
    {
        if (plan == null)
            yield break;

        EnsureLobbyEquipmentDictionaries();
        int loadsThisFrame = 0;
        for (int i = 0; i < plan.Armors.Count; i++)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;

            LobbyRosterArmorRequirement req = plan.Armors[i];
            yield return PreloadArmorRequirementAsync(req, cancelToken, stillCurrent);
            loadsThisFrame++;
            if (loadsThisFrame >= maxLoadsPerFrame)
            {
                loadsThisFrame = 0;
                yield return null;
            }
        }

        foreach (string modelKey in plan.WeaponModelKeys)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;

            yield return PreloadWeaponModelAsync(modelKey, cancelToken, stillCurrent);
            loadsThisFrame++;
            if (loadsThisFrame >= maxLoadsPerFrame)
            {
                loadsThisFrame = 0;
                yield return null;
            }
        }

        for (int i = 0; i < plan.Armors.Count; i++)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;
            WarmLobbyArmorForRequirement(plan.Armors[i]);
        }

        foreach (string modelKey in plan.WeaponModelKeys)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;
            WarmLobbyWeaponModel(modelKey);
        }
    }

    IEnumerator PreloadArmorRequirementAsync(
        LobbyRosterArmorRequirement requirement,
        CancellationToken cancelToken,
        Func<bool> stillCurrent)
    {
        ItemTable items = TablePacketServices.Items;
        Armor armor = items?.GetArmor(requirement.ItemId);
        if (armor?.Armorgrp == null)
            yield break;

        Armorgrp grp = armor.Armorgrp;
        int raceIndex = (byte)requirement.Race;
        if (raceIndex < 0 || grp.FirstModel == null || raceIndex >= grp.FirstModel.Length)
            yield break;

        string model = grp.FirstModel[raceIndex];
        if (string.IsNullOrEmpty(model))
            yield break;

        List<string> models = grp.AllModels != null && raceIndex >= 0 && raceIndex < grp.AllModels.Count
            ? grp.AllModels[raceIndex]
            : null;

        yield return PreloadArmorPrefabPathAsync(model, cancelToken, stillCurrent);
        if (models != null)
        {
            for (int i = 0; i < models.Count; i++)
            {
                if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                    yield break;
                yield return PreloadArmorPrefabPathAsync(models[i], cancelToken, stillCurrent);
            }
        }
    }

    IEnumerator PreloadArmorPrefabPathAsync(string model, CancellationToken cancelToken, Func<bool> stillCurrent)
    {
        if (string.IsNullOrEmpty(model) ||
            string.Equals(model, "None", StringComparison.OrdinalIgnoreCase))
            yield break;

        string resourcesPath = ArmorModelResourcesPath(model);
        if (resourcesPath == null)
            yield break;

        EnsureLobbyEquipmentDictionaries();
        if (_armors.ContainsKey(model))
            yield break;

        ResourceRequest load = Resources.LoadAsync<GameObject>(resourcesPath);
        while (load != null && !load.isDone)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;
            yield return null;
        }

        if (load == null || load.asset == null)
            yield break;
    }

    IEnumerator PreloadWeaponModelAsync(string modelKey, CancellationToken cancelToken, Func<bool> stillCurrent)
    {
        if (string.IsNullOrEmpty(modelKey))
            yield break;
        EnsureLobbyEquipmentDictionaries();
        if (_weapons.ContainsKey(modelKey))
            yield break;

        string[] parts = modelKey.Split('.');
        if (parts.Length < 2)
            yield break;

        string path = $"Data/Animations/{parts[0]}/{parts[1]}";
        ResourceRequest load = Resources.LoadAsync<GameObject>(path);
        if (load == null)
            yield break;

        while (!load.isDone)
        {
            if (cancelToken.IsCancellationRequested || (stillCurrent != null && !stillCurrent()))
                yield break;
            yield return null;
        }
    }

    static string ArmorModelResourcesPath(string model)
    {
        string[] folderFile = model.Split(".");
        if (folderFile.Length < 2)
            return null;
        return $"Data/Animations/{folderFile[0]}/{folderFile[1]}";
    }
}