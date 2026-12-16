
using System.Collections.Generic;
using UnityEngine;
using System;


[CreateAssetMenu(fileName = "NewEffectDatabase", menuName = "VFX/Effect Database")]
public class EffectDatabase : ScriptableObject
{
    public List<EffectData> effects = new List<EffectData>();



    [System.Serializable]
    public class EffectData
    {
        public int id;
        [Tooltip("Prefab asset root (stable reference). Runtime resolves the single BaseEffect on this root via EffectPrefabRoot.")]
        public GameObject prefab;
        [Tooltip("Use weapon_shot.int. The prefab is taken from the weapon section in StreamingAssets/Data/Meta/weapon_shot.int.")]
        public bool useWeaponShot;
        [Tooltip("Spiritshot. The same weapon section is used, but SpiritPrefab is taken instead of Prefab.")]
        public bool spiritShot;
        public string comment = "";
        public EffectSettings settings;

        [Tooltip("If enabled, cast timing uses HitTime only (flight time forced to 0). Use for melee / instant hit magic — no projectile travel in sync.")]
        public bool ignoreFlightTimeForCast;
    }

    [System.Obsolete("Editor SoT only. Runtime: EffectManager session registry / PlayEffect.")]
    public BaseEffect GetPrefab(int id)
    {
        EffectData data = effects.Find(e => e.id == id);
        if (data == null || data.prefab == null)
        {
            return null;
        }

        string pathHint = string.IsNullOrEmpty(data.comment)
            ? GlobalEffectDatabasePath
            : data.comment;
        return EffectPrefabRoot.RequireSingleBaseEffect(data.prefab, data.id, pathHint);
    }

    public const string GlobalEffectDatabasePath =
        "Assets/Scripts/Database/Effects/GlobalEffect.asset";

    [System.Obsolete("Editor SoT only. Runtime: EffectManager session registry / PlayEffect.")]
    public bool TryGetEffectData(int id, out EffectData data)
    {
        data = effects.Find(e => e.id == id);
        return data != null && data.prefab != null && !data.useWeaponShot;
    }

    [System.Obsolete("Runtime: EffectManager.ShouldIgnoreFlightTimeForCast")]
    public bool ShouldIgnoreFlightTimeForCast(int effectId)
    {
        EffectData data = effects.Find(e => e.id == effectId);
        // Missing row: do NOT force flight=0 — Blaze/Prominence etc. still need
        // leave (HitTime−flight) vs impact. Instant/melee must set the flag when registered.
        if (data == null)
            return false;
        return data.ignoreFlightTimeForCast;
    }
}
