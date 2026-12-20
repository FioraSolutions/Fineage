using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public partial class CompositeEffectV2
{
    void UnsubscribeV2Hit()
    {
        if (ProjectilePacketServices.Projectiles != null && _v2SubscribedHit)
        {
            ProjectilePacketServices.Projectiles.OnHitEffectProjectile -= HandleV2ProjectileHit;
            _v2SubscribedHit = false;
        }
    }

    void HandleV2AnimationShoot(string _)
    {
        _v2DirectShootObserved = true;
        MagicCastData cast = RequireCastData(nameof(HandleV2AnimationShoot));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float fromCast = Time.time - cast.StartTime;
        float expected = cast.AnimationShotAtSeconds;
        // Debug.Log(
            // $"{DebugPrefix} [MAGIC_SHOOT_SOURCE] source=AnimationEvent " +
            // $"fromCast={fromCast:F3}s expected={expected:F3}s delta={fromCast - expected:F3}s.");
#endif
        if (DeferShootUntilServerWall("direct"))
            return;

        ProcessV2Shoot("direct");
    }

    /// <summary>
    /// Flying skills release at server hitTime − flightTime (Mobius launch / MagicSkillLaunched wall), which can be
    /// later than an early AttackShot on a stretched Mix clip. When before that wall, queue the shoot pass instead of
    /// spawning the fly projectile now.
    /// </summary>
    bool DeferShootUntilServerWall(string channel)
    {
        MagicCastData cast = RequireCastData(nameof(DeferShootUntilServerWall));
        if (cast.FlightTime <= 0.001f)
            return false;

        float wall = cast.StartTime + Mathf.Max(0f, cast.serverTimeToShoot);
        if (Time.time + 0.001f >= wall)
            return false;

        ScheduleDeferredShootAt(wall, channel);
        return true;
    }

    void ScheduleDeferredShootAt(float wallTime, string channel)
    {
        for (int i = 0; i < _pendingDelayed.Count; i++)
        {
            PendingV2Part pending = _pendingDelayed[i];
            if (pending != null && !string.IsNullOrEmpty(pending.DeferredShootChannel))
                return;
        }

        _pendingDelayed.Add(new PendingV2Part
        {
            Part = null,
            SpawnAtTime = wallTime,
            DeferredShootChannel = channel
        });
        StartV2PendingRoutineIfNeeded();
    }
}
