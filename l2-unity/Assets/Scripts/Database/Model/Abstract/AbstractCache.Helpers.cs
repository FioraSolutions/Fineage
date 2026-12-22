using System;
using System.Collections.Generic;
using UnityEngine;

public abstract partial class AbstractCache : AbstractGetCache
{
    protected GameObject LoadArmorModel(string model)
    {
        if (string.IsNullOrEmpty(model) ||
            string.Equals(model, "None", StringComparison.OrdinalIgnoreCase))
            return null;

        string[] folderFile = model.Split(".");

        if (folderFile.Length < 2) return null;


        string package = folderFile[0];
        string asset = folderFile[1];
        GameObject armorPiece = (GameObject)Resources.Load($"Data/Animations/{package}/{asset}");
        if (armorPiece != null)
            return armorPiece;

        // Interlude Armorgrp mixes casing on accessory packages/race prefixes
        // (e.g. Lineageaccessory.Mfighter_partymask_m000_a vs LineageAccessory/MFighter_partymask_m000_a).
        string canonPackage = CanonicalArmorModelPackage(package);
        string canonAsset = CanonicalRacePrefixAsset(asset);
        if (canonPackage != package || canonAsset != asset)
        {
            armorPiece = (GameObject)Resources.Load($"Data/Animations/{canonPackage}/{canonAsset}");
            if (armorPiece != null)
                return armorPiece;
            if (canonPackage != package)
                armorPiece = (GameObject)Resources.Load($"Data/Animations/{canonPackage}/{asset}");
        }

        return armorPiece;
    }

    static string CanonicalArmorModelPackage(string package)
    {
        if (string.IsNullOrEmpty(package))
            return package;
        if (string.Equals(package, "lineageaccessory", StringComparison.OrdinalIgnoreCase))
            return "LineageAccessory";
        return package;
    }

    static string CanonicalRacePrefixAsset(string asset)
    {
        if (string.IsNullOrEmpty(asset))
            return asset;
        int under = asset.IndexOf('_');
        if (under <= 0)
            return asset;
        string prefix = asset.Substring(0, under);
        string canon = CanonicalSysTexturePackage(prefix);
        if (string.Equals(canon, prefix, StringComparison.Ordinal))
            return asset;
        return canon + asset.Substring(under);
    }

    /// <summary>
    /// Prefab for npcgrp <c>Package.Mesh</c>. The package must be an original animations package; its meshes are
    /// searched in the folders <see cref="ImportedMeshFolders"/> lists for it. Not found returns null; the caller
    /// reports it with <see cref="ImportedMeshFolders.Describe"/>.
    /// </summary>
    protected GameObject LoadNpc(string meshname)
    {
        string[] folderFile = meshname.Split(".");

        if (folderFile.Length < 2)
        {
            return null;
        }

        if (!ImportedMeshFolders.TryGetFolderEntries(folderFile[0], out ImportedMeshFolders.FolderEntry[] entries))
            return null;

        for (int f = 0; f < entries.Length; f++)
        {
            GameObject found = LoadNpcFromFolder(entries[f], folderFile[1]);
            if (found != null)
                return found;
        }

        return null;
    }

    static GameObject LoadNpcFromFolder(ImportedMeshFolders.FolderEntry entry, string assetName)
    {
        string folder = entry.ResourcesRoot + entry.Folder + "/" + assetName;
        GameObject[] loaded = Resources.LoadAll<GameObject>(folder);
        GameObject best = null;
        int bestScore = -1;
        for (int i = 0; i < loaded.Length; i++)
        {
            GameObject go = loaded[i];
            if (go == null || go.name != assetName)
                continue;
            int score = ScoreNpcPrefab(go);
            if (score > bestScore)
            {
                bestScore = score;
                best = go;
            }
        }

        if (best != null)
            return best;

        return Resources.Load<GameObject>(folder + "/" + assetName);
    }

    static int ScoreNpcPrefab(GameObject go)
    {
        int score = 0;
        if (go.GetComponent<MonsterEntity>() != null || go.GetComponentInChildren<MonsterEntity>(true) != null)
            score += 100;
        if (go.GetComponent<NpcEntity>() != null || go.GetComponentInChildren<NpcEntity>(true) != null)
            score += 100;
        if (go.GetComponent<CharacterController>() != null ||
            go.GetComponentInChildren<CharacterController>(true) != null)
            score += 20;
        if (go.transform.Find("click_area") != null)
            score += 10;
        score += go.GetComponents<MonoBehaviour>().Length;
        return score;
    }

    protected GameObject LoadWeaponModel(string model)
    {
        GameObject weapon = LoadUkxPrefab(model);
        // Debug.Log(weapon != null
            // ? $"Successfully loaded weapon {model} model."
            // : $"Can't find weapon model {model}");
        return weapon;
    }
}
