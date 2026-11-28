using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class HitManager
{
    public void BindProjectileHits()
    {
        TrySubscribeProjectileHits();
    }

    private void TrySubscribeProjectileHits()
    {
        if (_projectileHitSubscribed || ProjectilePacketServices.Projectiles == null)
        {
            return;
        }

        ProjectilePacketServices.Projectiles.OnHitMonster += OnProjectileHitMonster;
        _projectileHitSubscribed = true;
    }

    private void UnsubscribeProjectileHits()
    {
        if (!_projectileHitSubscribed)
        {
            return;
        }

        if (ProjectilePacketServices.Projectiles != null)
        {
            ProjectilePacketServices.Projectiles.OnHitMonster -= OnProjectileHitMonster;
        }

        _projectileHitSubscribed = false;
    }

    private void OnProjectileHitMonster(
        GameObject prefab,
        Transform target,
        Vector3 hitPointCollider,
        Vector3 hitDirection,
        int attackerEntityId)
    {
        // Every arrow is booked (bow attack and bow skill, HitManager.Ranged). Anything else that reaches its target is
        // not HitManager's: magic projectiles present their impact through the magic pipeline.
        TryPresentArrowArrival(prefab, target, hitPointCollider, hitDirection);
    }
}
