using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

public abstract partial class AbstractGetCache
{
    protected static string CanonicalSysTexturePackage(string folder)
    {
        if (string.IsNullOrEmpty(folder))
            return folder;
        switch (folder.ToLowerInvariant())
        {
            case "mmagic": return "MMagic";
            case "fmagic": return "FMagic";
            case "mfighter": return "MFighter";
            case "ffighter": return "FFighter";
            case "melf": return "MElf";
            case "felf": return "FElf";
            case "mdarkelf": return "MDarkElf";
            case "fdarkelf": return "FDarkElf";
            case "mdwarf": return "MDwarf";
            case "fdwarf": return "FDwarf";
            case "morc": return "MOrc";
            case "forc": return "FOrc";
            case "mshaman": return "MShaman";
            case "fshaman": return "FShaman";
            case "dropitemstex": return "DropItemsTex";
            case "lineagenpcstex": return "LineageNpcsTex";
            case "lineageweaponstex": return "LineageWeaponsTex";
            case "lineageaccessorytex": return "LineageAccessoryTex";
            default:
                return char.ToUpperInvariant(folder[0]) + folder.Substring(1);
        }
    }

    protected GameObject LoadUkxPrefab(string model)
    {
        if (string.IsNullOrEmpty(model))
            return null;

        string[] parts = model.Split('.');
        if (parts.Length < 2)
            return null;

        string pkg = parts[0];
        string asset = parts[1];

        GameObject go = Resources.Load<GameObject>($"Data/Animations/{pkg}/{asset}");
        if (go != null)
            return go;

        go = Resources.Load<GameObject>($"Data/Animations/{pkg}/{asset}/{asset}");
        if (go != null)
            return go;

        go = Resources.Load<GameObject>($"Data/StaticMeshes/{pkg}/{asset}");
        if (go != null)
            return go;

        return Resources.Load<GameObject>($"Data/StaticMeshes/{pkg}/{asset}/{asset}");
    }

    internal static IEnumerable<string> EnumerateUkxPrefabResourcePaths(string model)
    {
        if (string.IsNullOrEmpty(model))
            yield break;

        string[] parts = model.Split('.');
        if (parts.Length < 2)
            yield break;

        string pkg = parts[0];
        string asset = parts[1];
        yield return $"Data/Animations/{pkg}/{asset}";
        yield return $"Data/Animations/{pkg}/{asset}/{asset}";
        yield return $"Data/StaticMeshes/{pkg}/{asset}";
        yield return $"Data/StaticMeshes/{pkg}/{asset}/{asset}";
    }

    public GameObject GetWeaponById(int itemId)
    {
        Weapon weapon = TablePacketServices.Items.GetWeapon(itemId);
        if (weapon == null)
        {
            // Debug.LogWarning($"Can't find weapon {itemId} in ItemTable");
        }

        return GetWeapon(WeapongrpHandMeshes.ModelForHand(weapon.Weapongrp, leftHand: false));
    }

    public GameObject GetWeaponForHand(int itemId, bool leftHand)
    {
        Weapon weapon = TablePacketServices.Items.GetWeapon(itemId);
        if (weapon?.Weapongrp == null)
            return null;
        return GetWeapon(WeapongrpHandMeshes.ModelForHand(weapon.Weapongrp, leftHand));
    }

    public GameObject GetEtcById(int itemId)
    {
        EtcItem etcItem = TablePacketServices.Items.GetEtcItem(itemId);
        if (etcItem?.EtcItemgrp == null || string.IsNullOrEmpty(etcItem.EtcItemgrp.Model))
            return null;

        return GetEtcItem(etcItem.EtcItemgrp.Model);
    }

    public GameObject GetWeapon(string model)
    {
        if (string.IsNullOrEmpty(model))
            return null;
        if (_weapons == null)
            _weapons = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        if (_weapons.TryGetValue(model, out GameObject cached) && cached != null)
            return cached;

        GameObject loaded = LoadWeaponModel(model);
        if (loaded == null)
            return null;
        _weapons[model] = loaded;
        return loaded;
    }
}
