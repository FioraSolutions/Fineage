using System;
using UnityEngine.ProBuilder;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class ProjectileManager : AbstractProjectile, IProjectileManager
{
    private void AttachCastTimingSnapshot(ProjectileData projectile)
    {
        MagicCastData castData = ResolveLaunchCastData(projectile);
        if (castData == null)
        {
            projectile.castStartTimeSnapshot = -1f;
            projectile.castServerShootSnapshot = -1f;
            projectile.castServerHitSnapshot = -1f;
            projectile.projectileLaunchGlobalFromCast = -1f;
            return;
        }

        projectile.castStartTimeSnapshot = castData.StartTime;
        projectile.castServerShootSnapshot = castData.serverTimeToShoot;
        projectile.castServerHitSnapshot = castData.HitTime;
        projectile.projectileLaunchGlobalFromCast = Time.time - castData.StartTime;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Debug.Log(
            // $"{MagicProjectileSyncTag} LAUNCH id={projectile.id} impactType={projectile.impactType} " +
            // $"launchGlobalFromCast={projectile.projectileLaunchGlobalFromCast:F3}s " +
            // $"serverShoot={projectile.castServerShootSnapshot:F3}s serverHit={projectile.castServerHitSnapshot:F3}s " +
            // $"deltaLaunchToShoot={projectile.projectileLaunchGlobalFromCast - projectile.castServerShootSnapshot:F3}s " +
            // $"configuredFly={projectile.flytime:F3}s distance={projectile.distance:F3}m.");
#endif
    }

    static MagicCastData ResolveLaunchCastData(ProjectileData projectile)
    {
        if (projectile != null && projectile.attackerEntityId > 0)
        {
            Entity caster = EntityActionSkill.ResolveEntity(projectile.attackerEntityId);
            if (caster != null)
            {
                MagicCastData fromCaster = caster.GetMagicCastData();
                if (fromCaster != null)
                    return fromCaster;
            }
        }

        return null;
    }

    public void StopProjectile(int projectileId)
    {
        if (activeProjectiles.TryGetValue(projectileId, out ProjectileData projectile))
            TeardownProjectile(projectile, projectileId);
    }

    public void StopAllProjectilesForAttacker(int attackerEntityId)
    {
        if (attackerEntityId == 0 || activeProjectiles.Count == 0)
            return;

        var remove = new List<int>();
        foreach (KeyValuePair<int, ProjectileData> pair in activeProjectiles)
        {
            ProjectileData projectile = pair.Value;
            if (projectile != null && projectile.attackerEntityId == attackerEntityId)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
        {
            int id = remove[i];
            if (activeProjectiles.TryGetValue(id, out ProjectileData projectile))
                TeardownProjectile(projectile, id);
        }
    }

    void TeardownProjectile(ProjectileData projectile, int projectileId)
    {
        if (projectile == null)
            return;

        projectile.isActive = false;
        if (projectile.prefab != null)
            ReleaseProjectilePrefab(projectile);

        activeProjectiles.Remove(projectileId);
    }

    void ReleaseProjectilePrefab(ProjectileData projectile)
    {
        GameObject prefab = projectile.prefab;
        if (prefab == null)
            return;

        if (projectile.impactType == ProjectileImpactType.ArrowStick)
        {
            if (prefab.transform.parent != null)
                return;

            CompositeProjectileLaunchHelper.SetPartVisualsVisible(prefab.transform, false);
            prefab.transform.SetParent(null, false);
            prefab.SetActive(false);
            if (ObjectPoolPacketServices.Pool == null
                || !ObjectPoolPacketServices.Pool.ReturnToPool(ObjectType.Arrow, prefab))
                DestroyProjectileObject(prefab);
            return;
        }

        if (ProjectileImpactTeardown.ShouldHideVisualsOnRemoval(projectile.impactType))
            CompositeProjectileLaunchHelper.SetPartVisualsVisible(prefab.transform, false);
        if (ProjectileImpactTeardown.ShouldDestroyPrefabOnRemoval(projectile.impactType))
            DestroyProjectileObject(prefab);
    }
}
