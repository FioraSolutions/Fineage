using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;
using VContainer;

public partial class ProjectileManager
{
    private void Update()
    {

        List<int> projectilesToRemove = new List<int>();

        foreach (var pair in activeProjectiles)
        {
            int projectileId = pair.Key;
            ProjectileData projectile = pair.Value;
            try
            {
                if (!projectile.isActive || !UpdateProjectile(projectile))
                {
                    projectilesToRemove.Add(projectileId);
                }
            }
            catch (InvalidCastException)
            {
                // Debug.LogError($"Error updating projectile {projectileId}: {ex.Message}");
                projectilesToRemove.Add(projectileId);
            }
            catch (MissingReferenceException)
            {
                // Debug.LogError(
                    // $"[ProjectileUpdateException] MissingReference id={projectileId} " +
                    // $"prefabNull={(projectile?.prefab == null)} transformNull={(projectile?.transform == null)} " +
                    // $"targetNull={(projectile?.targetTransform == null)} msg={ex.Message}");
                projectilesToRemove.Add(projectileId);
            }


        }

        foreach (int projectileId in projectilesToRemove)
        {
            if (activeProjectiles.TryGetValue(projectileId, out ProjectileData projectile))
            {
                Entity hit = ResolveProjectileTarget(projectile);
                if (projectile.prefab != null)
                {
                    CompositeProjectileLaunchHelper.SetPartVisualsVisible(projectile.prefab.transform, false);
                    if (projectile.impactType == ProjectileImpactType.EffectOnly)
                        DestroyProjectileObject(projectile.prefab);
                }
                activeProjectiles.Remove(projectileId);
                if (hit != null)
                    EntityActionPendingDeath.Flush(hit);
            }
        }

        EntityActionPendingDeath.Tick();
    }
}
