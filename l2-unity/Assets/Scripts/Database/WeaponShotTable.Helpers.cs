using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class WeaponShotTable
{
    void Load()
    {
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
        {
            // Debug.LogWarning("WeaponShotTable: file not found: " + path);
            return;
        }

        string section = null;
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith(";"))
                continue;

            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line.Substring(1, line.Length - 2).Trim();
                continue;
            }

            int split = line.IndexOf('=');
            if (split <= 0 || string.IsNullOrEmpty(section))
                continue;

            string key = line.Substring(0, split).Trim();
            string value = line.Substring(split + 1).Trim();
            if (value.Length == 0)
                continue;
            if (key.Equals("Prefab", StringComparison.OrdinalIgnoreCase))
                _prefabPaths[section] = value;
            else if (key.Equals("SpiritPrefab", StringComparison.OrdinalIgnoreCase))
                _spiritPrefabPaths[section] = value;
        }

        _weaponShotPrefabIds.Clear();
        foreach (KeyValuePair<string, string> pair in _prefabPaths)
            RememberWeaponShotResourcePath(pair.Value);
        foreach (KeyValuePair<string, string> pair in _spiritPrefabPaths)
            RememberWeaponShotResourcePath(pair.Value);
        RememberWeaponShotResourcePath("Data/Effects/imported-missing/it_soul_shot_d_ca/it_soul_shot_d_ca_composite");
        RememberWeaponShotResourcePath("Data/Effects/imported-missing/it_spirit_shot_d_ca/it_spirit_shot_d_ca_composite");
    }

    void RememberWeaponShotResourcePath(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath))
            return;
        BaseEffect prefab = Resources.Load<BaseEffect>(resourcePath);
        if (prefab == null)
            return;
        _weaponShotPrefabIds.Add(prefab.GetInstanceID());
    }

    /// <summary>
    /// Soulshot / spiritshot composites (including beast it_* shots) are not skill-cast roots — they must not require
    /// <see cref="SkillCastVisualTag"/> when played through skill visuals or <see cref="EffectManager.PlayEffect"/>.
    /// </summary>
    public static bool IsStandaloneWeaponShotCompositeTemplate(BaseEffect effect)
    {
        if (effect == null)
            return false;
        WeaponShotTable table = TablePacketServices.WeaponShots;
        if (table == null)
            table = Instance;
        return table != null && table._weaponShotPrefabIds.Contains(effect.GetInstanceID());
    }

    static string ResolveSection(Gear gear)
    {
        if (gear == null)
            return "HAND";
        return WeaponShotSectionResolver.Resolve(
            gear.CombatStyle,
            gear.RightHandWeaponType,
            gear.LeftHandWeaponType);
    }
}
