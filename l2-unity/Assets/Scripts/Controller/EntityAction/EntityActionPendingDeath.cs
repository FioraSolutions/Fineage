using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holds a Die packet until the matching skill / projectile hit has resolved visually, so a
/// Power Shot (and any other skill kill) still plays the death pipeline instead of despawning
/// mid-flight.
/// </summary>
public static class EntityActionPendingDeath
{
    // Mobius onMagicHitTimer sends MagicSkillLaunched, the damage and Die in one step at hitTime: the server never waits
    // for a bolt's flight. The only thing the client may wait for is a projectile instance it really spawned and that is
    // still flying toward the dying entity; the death plays the frame that projectile lands or is removed. A skill
    // without a projectile (Sonic Rage, Triple Slash ...) never defers: there is no timer here.

    struct Queued
    {
        public Entity Entity;
        public bool AlreadyCorpse;
        public string Source;
    }

    static readonly Dictionary<int, Queued> QueuedDeaths = new Dictionary<int, Queued>();

    public static bool ShouldDefer(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return false;
        return HasInboundProjectile(entity);
    }

    public static void Queue(Entity entity, bool alreadyCorpse, string source)
    {
        if (entity == null || entity.Identity == null)
            return;
        int id = entity.Identity.Id;
        if (CombatTrace.Enabled)
            CombatTrace.Write("death.deferred", "id=" + id + " source=" + source + " projectile=" + HasInboundProjectile(entity));
        QueuedDeaths[id] = new Queued
        {
            Entity = entity,
            AlreadyCorpse = alreadyCorpse,
            Source = source
        };
    }

    /// <summary>A projectile toward <paramref name="entity"/> landed: its queued death plays now.</summary>
    public static void Flush(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return;
        int id = entity.Identity.Id;
        if (!QueuedDeaths.TryGetValue(id, out Queued queued))
            return;
        if (HasInboundProjectile(entity))
            return; // another live projectile of the same volley is still flying at it
        QueuedDeaths.Remove(id);
        PlayQueued(queued);
    }

    /// <summary>
    /// Per frame (ProjectileManager.Update, after its removals): a queued death whose target has no live projectile
    /// left plays. This covers every removal path (hit, despawn, destroyed prefab) without a timeout.
    /// </summary>
    public static void Tick()
    {
        if (QueuedDeaths.Count == 0)
            return;

        List<int> ready = null;
        foreach (var kv in QueuedDeaths)
        {
            Entity entity = kv.Value.Entity;
            if (entity != null && HasInboundProjectile(entity))
                continue;
            ready ??= new List<int>();
            ready.Add(kv.Key);
        }
        if (ready == null)
            return;
        for (int i = 0; i < ready.Count; i++)
        {
            int id = ready[i];
            if (!QueuedDeaths.TryGetValue(id, out Queued queued))
                continue;
            QueuedDeaths.Remove(id);
            PlayQueued(queued);
        }
    }

    static void PlayQueued(Queued queued)
    {
        Entity entity = queued.Entity;
        if (entity == null)
        {
            Debug.LogError("[PendingDeath] queued death dropped: entity destroyed source=" + queued.Source);
            return;
        }
        EntityActionVisual.PlayDeath(entity, queued.AlreadyCorpse);
    }

    static bool HasInboundProjectile(Entity entity)
    {
        IProjectileManager projectiles = ProjectilePacketServices.Projectiles;
        return projectiles != null && projectiles.HasInboundToward(entity);
    }
}
