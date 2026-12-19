using System.Collections.Generic;
using UnityEngine;

/// <summary>One error per missing hero-weapon effect asset (item id + Resources path).</summary>
public static class WeaponHeroEffectLog
{
    static readonly HashSet<string> Seen = new HashSet<string>();

    public static void MissingPrefabOnce(int itemId, string lineageEffectName, string resourcesPath)
    {
        if (itemId == 0 || string.IsNullOrEmpty(resourcesPath))
            return;

        string key = itemId + "|" + resourcesPath;
        lock (Seen)
        {
            if (!Seen.Add(key))
                return;
        }

        Debug.LogError(
            "[WeaponHeroGlow] missing effect prefab for hero weapon itemId=" + itemId +
            " effect=" + lineageEffectName +
            " expected Resources/" + resourcesPath +
            ".prefab (generate with Unity -executeMethod L2EffectGeneratorWindow.GenerateHeroWeaponGlowCli).");
    }

    public static void MissingEffectNameOnce(int itemId)
    {
        if (itemId == 0)
            return;

        string key = "noeffect:" + itemId;
        lock (Seen)
        {
            if (!Seen.Add(key))
                return;
        }

        Debug.LogError(
            "[WeaponHeroGlow] is_hero weapon itemId=" + itemId +
            " has no effA/effB in weapongrp_interlude.");
    }
}