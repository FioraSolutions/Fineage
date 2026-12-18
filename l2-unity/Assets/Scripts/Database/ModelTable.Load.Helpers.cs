using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ModelTable : AbstractCache
{
    private void CacheFaces()
    {
        _faces = new GameObject[RACE_COUNT, FACE_COUNT];

        for (int r = 0; r < RACE_COUNT; r++)
        {
            CharacterRaceAnimation raceId = (CharacterRaceAnimation)r;
            string folder = RaceFolder(raceId);
            for (int f = 0; f < FACE_COUNT; f++)
                _faces[r, f] = Resources.Load<GameObject>(folder + "/Faces/" + raceId + "_f_" + f);
        }
    }

    private void CacheHair()
    {
        _hair = new GameObject[RACE_COUNT, HAIR_STYLE_COUNT * HAIR_COLOR_COUNT * 2];

        for (int r = 0; r < RACE_COUNT; r++)
        {
            CharacterRaceAnimation raceId = (CharacterRaceAnimation)r;
            string folder = RaceFolder(raceId);
            for (int style = 0; style < HAIR_STYLE_COUNT; style++)
            {
                bool allowAh = HairGrpCatalog.AllowsSlot(raceId, (byte)style, backHair: false);
                bool allowBh = HairGrpCatalog.AllowsSlot(raceId, (byte)style, backHair: true);
                for (int color = 0; color < HAIR_COLOR_COUNT; color++)
                {
                    // Style-major: each style owns HAIR_COLOR_COUNT colour pairs (ah + bh).
                    // Must match GetHair's index, or the lookup reads another style's mesh.
                    int index = style * (HAIR_COLOR_COUNT * 2) + color * 2;
                    string hairPrefix = folder + "/Hair/" + raceId + "_h_" + style + "_" + color;
                    _hair[r, index] = allowAh ? Resources.Load<GameObject>(hairPrefix + "_ah") : null;
                    _hair[r, index + 1] = allowBh ? Resources.Load<GameObject>(hairPrefix + "_bh") : null;
                }
            }
        }
    }

    private void CacheWeapons()
    {
        _weapons = new Dictionary<string, GameObject>();
        int success = 0;
        foreach (KeyValuePair<int, Weapon> pair in TablePacketServices.Items.Weapons)
        {
            if (pair.Value?.Weapongrp == null)
                continue;
            foreach (string model in WeapongrpHandMeshes.EnumerateModelKeys(pair.Value.Weapongrp))
            {
                if (string.IsNullOrEmpty(model) || _weapons.ContainsKey(model))
                    continue;
                GameObject go = LoadWeaponModel(model);
                if (go == null)
                    continue;
                _weapons[model] = go;
                success++;
            }
        }
    }
}
