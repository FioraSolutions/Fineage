using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public partial class EffectManager
{
    static readonly HashSet<string> MissingPrefabLogged = new HashSet<string>(StringComparer.Ordinal);

    public void PlayEffect(int id, Transform target, MagicCastData castData = null)
    {
        // PlayEffect parents under target — container is only for impact proxies.
        EnsureActiveEffectsContainer();

        RuntimeEffect entry;
        bool found;
        using (MagicSkillUseTrace.Measure("effect.find"))
            found = TryGetRuntime(id, out entry);

        BaseEffect prefab;
        using (MagicSkillUseTrace.Measure("effect.prefab"))
            prefab = ResolvePrefab(found ? entry : default, found, target);

        if (!found || prefab == null || target == null)
        {
            string mesh = target != null ? EffectBoneAliasResolver.PrimaryMeshNameForEntity(target.gameObject) : "-";
            string key = id + "|" + mesh;
            if (MissingPrefabLogged.Add(key))
            {
                Debug.LogError(
                    "[EffectManager] missing charge/effect prefab id=" + id +
                    " found=" + found +
                    " prefab=" + (prefab != null ? prefab.name : "null") +
                    " targetMesh=" + mesh +
                    " comment=" + (found ? entry.Comment : ""));
            }
            return;
        }

        if (!WorldShortEffectVisibility.ShouldShowEphemeralPlayEffect(id, target))
            return;

        if (!TryGateSkillFx(target, castData, out _))
            return;

        CompositeEffectV2 srcV2 = prefab as CompositeEffectV2;
        ShotOrbDebug.Log(
            "[ShotOrb] EffectManager spawn id=" + id +
            " prefab=" + prefab.name +
            " type=" + prefab.GetType().Name +
            " srcParts=" + (srcV2 != null ? srcV2.DebugV2PartCount.ToString() : "n/a") +
            " cast=" + (castData != null) +
            " shoot=" + (castData != null ? castData.serverTimeToShoot.ToString("0.###") : "-"));

        BaseEffect instance;
        using (MagicSkillUseTrace.Measure("effect.instantiate"))
            instance = Instantiate(prefab, target.position, target.rotation, target);
        using (MagicSkillUseTrace.Measure("effect.inject"))
            InjectSpawned(instance);

        instance.gameObject.SetActive(true);
        using (MagicSkillUseTrace.Measure("effect.setup"))
            instance.Setup(entry.Settings, castData, target);
        if (found && entry.UseWeaponShot && instance is CompositePrefabEffect weaponShotComposite)
            weaponShotComposite.BindStandaloneWeaponShotPlayback();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // EffectDoublePlayLog.TrackManagerPlay(id, prefab != null ? prefab.name : "null");
#endif
        using (MagicSkillUseTrace.Measure("effect.play"))
            instance.Play();
        if (!TrackFxBudget(instance.gameObject, target, castData))
        {
            Debug.LogError(
                "[EffectManager] charge/effect id=" + id + " lost T2/T3 FX budget after play objectId=" +
                ResolveCasterEntityId(target));
            EffectSettings settings = entry.Settings;
            FineageObjectDestroy.Destroy(instance.gameObject, settings != null
                ? settings.defaultLifeTime + settings.hideTime
                : 4f);
        }
        CompositeEffectV2 v2 = instance as CompositeEffectV2;
        ShotOrbDebug.Log(
            "[ShotOrb] EffectManager.Play done id=" + id +
            " instance=" + instance.name +
            " isV2=" + (v2 != null) +
            " cloneParts=" + (v2 != null ? v2.DebugV2PartCount.ToString() : "n/a") +
            " active=" + instance.gameObject.activeInHierarchy);
    }

    BaseEffect ResolvePrefab(RuntimeEffect entry, bool found, Transform target)
    {
        if (!found)
            return null;

        if (entry.UseWeaponShot)
        {
            Gear gear = target != null ? target.GetComponentInParent<Gear>() : null;
            BaseEffect listed = TablePacketServices.WeaponShots.ResolvePrefab(gear, entry.SpiritShot);
            if (listed != null)
                return listed;
        }

        return entry.Prefab;
    }
}
