using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public partial class EffectManager
{
    public const string GlobalEffectDatabaseAssetPath = EffectDatabase.GlobalEffectDatabasePath;

    void BuildRegistry()
    {
        _byId.Clear();
        _byComment.Clear();
        _retainedAssets.Clear();
        _registryBuilt = false;

        if (database == null || database.effects == null)
        {
            throw new InvalidOperationException(
                "[EffectManager] BuildRegistry: database missing path=" +
                GlobalEffectDatabaseAssetPath);
        }

        for (int i = 0; i < database.effects.Count; i++)
        {
            EffectDatabase.EffectData row = database.effects[i];
            if (row == null)
                continue;

            if (!row.useWeaponShot && row.prefab == null)
            {
                throw new InvalidOperationException(
                    "[EffectManager] BuildRegistry missing prefab root id=" + row.id +
                    " comment=" + row.comment + " database=" +
                    GlobalEffectDatabaseAssetPath);
            }

            BaseEffect playable = null;
            if (!row.useWeaponShot)
            {
                string prefabPath = ResolvePrefabPathForRegistry(row);
                playable = EffectPrefabRoot.RequireSingleBaseEffect(row.prefab, row.id, prefabPath);
            }

            var entry = new RuntimeEffect
            {
                Id = row.id,
                Prefab = playable,
                Settings = row.settings,
                UseWeaponShot = row.useWeaponShot,
                SpiritShot = row.spiritShot,
                IgnoreFlightTimeForCast = row.ignoreFlightTimeForCast,
                Comment = row.comment,
            };
            _byId[row.id] = entry;

            if (!string.IsNullOrEmpty(row.comment) && !_byComment.ContainsKey(row.comment))
                _byComment[row.comment] = entry;

            if (playable != null)
            {
                _retainedAssets.Add(playable);
                if (playable.gameObject != null)
                    _retainedAssets.Add(playable.gameObject);
                playable.CollectReferencedPrefabs(_retainedAssets);
            }

            if (row.settings != null)
                _retainedAssets.Add(row.settings);
        }

        _registryBuilt = _byId.Count > 0;
    }

    static string ResolvePrefabPathForRegistry(EffectDatabase.EffectData row)
    {
#if UNITY_EDITOR
        string path = AssetDatabase.GetAssetPath(row.prefab);
        if (!string.IsNullOrEmpty(path))
        {
            return path;
        }
#endif
        if (!string.IsNullOrEmpty(row.comment))
        {
            return row.comment;
        }

        return GlobalEffectDatabaseAssetPath + "#id=" + row.id;
    }

    void EnsureRegistry()
    {
        if (!_registryBuilt)
            BuildRegistry();
    }

    bool TryGetRuntime(int id, out RuntimeEffect entry)
    {
        EnsureRegistry();
        return _byId.TryGetValue(id, out entry);
    }

    /// <summary>
    /// True when the registry can resolve a playable prefab for <paramref name="id"/>.
    /// Callers use this to skip <see cref="PlayEffect"/> for skills that simply have no art,
    /// instead of asking it to play and collecting an abort warning on every cast.
    /// </summary>
    public bool HasEffect(int id)
    {
        EnsureRegistry();
        return _byId.TryGetValue(id, out RuntimeEffect entry)
            && (entry.Prefab != null || entry.UseWeaponShot);
    }
}