using System;
using UnityEngine;
using System.Collections.Generic;
using VContainer;

public partial class HitManager
{
    /// <summary>
    /// Where and which way a skill projectile (ProjectileImpactType.EffectOnly: Wind Strike, Fireball, ...) lands, for
    /// the skill's own impact parts (the skill.usk <c>_ta</c> overlay). It plays nothing itself: the generic physical
    /// hit art (NormalImpact / SoulshotImpact, weapon-hit sound) belongs to the weapon-hit pipeline
    /// (<see cref="TryPresentMeleeHitFromAttackPacket"/>) and must not appear on a spell.
    /// </summary>
    public bool TryResolveProjectileEffectHit(
        GameObject projectilePrefab,
        Vector3 hitPoint,
        Vector3 hitDirection,
        int attackerEntityId,
        Func<Transform, bool> isFromTrackedProjectile,
        out Vector3 resolvedHitPoint,
        out Vector3 resolvedHitDirection)
    {
        resolvedHitPoint = hitPoint;
        resolvedHitDirection = Vector3.forward;

        if (projectilePrefab == null || isFromTrackedProjectile == null)
        {
            return false;
        }

        Transform attacker = projectilePrefab.transform;
        if (attacker == null || !isFromTrackedProjectile(attacker))
        {
            return false;
        }

        Entity attackerEntity = ResolveEntityFromWorld(attackerEntityId);
        Entity targetEntity = null;
        if (attackerEntity != null && attackerEntity.TargetId > 0)
        {
            targetEntity = ResolveEntityFromWorld(attackerEntity.TargetId);
        }

        Vector3 casterPos = attackerEntity != null && attackerEntity.transform != null
            ? attackerEntity.transform.position
            : projectilePrefab.transform.position;
        Vector3 targetPos = targetEntity != null && targetEntity.transform != null
            ? targetEntity.transform.position
            : resolvedHitPoint;
        resolvedHitDirection = VectorWorldUtils.ResolveImpactDirection(
            projectilePrefab.transform.position,
            resolvedHitPoint,
            casterPos,
            targetPos,
            hitDirection);

        return true;
    }

    private static void LogSoulshotImpactOrientation(
        Entity attacker,
        Entity target,
        Vector3 hitPoint,
        Vector3 spawnPoint,
        Vector3 resolvedImpactDir)
    {
        Transform attackerTf = ResolveAttackerTransform(attacker);
        Transform targetTf = target != null ? target.transform : null;

        Vector3 attackerPos = attackerTf != null ? attackerTf.position : Vector3.zero;
        Vector3 attackerFwd = Flat(attackerTf != null ? attackerTf.forward : Vector3.forward);
        Vector3 targetPos = targetTf != null ? targetTf.position : hitPoint;
        Vector3 targetFwd = Flat(targetTf != null ? targetTf.forward : Vector3.forward);
        float radius = ResolveTargetCollisionRadius(target);

        Vector3 playerToHit = Flat(hitPoint - attackerPos);
        Vector3 playerToTarget = Flat(targetPos - attackerPos);
        Vector3 resolved = Flat(resolvedImpactDir);

        float angResolvedVsP2T = AngleDeg(resolved, playerToTarget);
        float angResolvedVsP2H = AngleDeg(resolved, playerToHit);
        float angResolvedVsAttackerFwd = AngleDeg(resolved, attackerFwd);
        float angResolvedVsTargetFwd = AngleDeg(resolved, targetFwd);

        string source = attackerTf != null && targetTf != null ? "PLAYER_TO_TARGET_ENTITY" : "PLAYER_TO_HIT_FALLBACK";
        int attackerId = attacker != null && attacker.Identity != null ? attacker.Identity.Id : 0;
        int targetId = target != null && target.Identity != null ? target.Identity.Id : 0;

        // Debug.Log(
            // $"{IMPACT_DEBUG_TAG} soulshotOrient source={source} " +
            // $"attackerId={attackerId} targetId={targetId} " +
            // $"attackerPos={attackerPos} attackerFwd={attackerFwd} " +
            // $"targetPos={targetPos} targetFwd={targetFwd} hitPoint={hitPoint} " +
            // $"spawnPoint={spawnPoint} collisionRadius={radius:F3} " +
            // $"playerToTarget={playerToTarget} playerToHit={playerToHit} resolved={resolved} " +
            // $"angResolvedVsP2T={angResolvedVsP2T:F1} angResolvedVsP2H={angResolvedVsP2H:F1} " +
            // $"angResolvedVsAttackerFwd={angResolvedVsAttackerFwd:F1} angResolvedVsTargetFwd={angResolvedVsTargetFwd:F1}");
    }
}
