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
        public int ObjectId;
        public bool AlreadyCorpse;
        public string Source;
    }

    // Keyed by Entity reference identity (never ObjectId alone) so a respawned or pooled instance
    // reusing the same ObjectId can never be confused with an earlier entity's queued death.
    static readonly List<Queued> QueuedDeaths = new List<Queued>();

    static int IndexOfEntity(Entity entity)
    {
        for (int i = 0; i < QueuedDeaths.Count; i++)
        {
            if (ReferenceEquals(QueuedDeaths[i].Entity, entity))
                return i;
        }
        return -1;
    }

    public static bool HasQueued(Entity entity) => entity != null && IndexOfEntity(entity) >= 0;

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
        var entry = new Queued
        {
            Entity = entity,
            ObjectId = id,
            AlreadyCorpse = alreadyCorpse,
            Source = source
        };
        int idx = IndexOfEntity(entity);
        if (idx >= 0)
            QueuedDeaths[idx] = entry;
        else
            QueuedDeaths.Add(entry);
    }

    /// <summary>
    /// Cancels a queued death for <paramref name="entity"/> (matched strictly by reference identity)
    /// when the entity is revived, despawned, or torn down before the in-flight projectile lands.
    /// </summary>
    public static bool Cancel(Entity entity)
    {
        if (entity == null)
            return false;
        int idx = IndexOfEntity(entity);
        if (idx < 0)
            return false;
        QueuedDeaths.RemoveAt(idx);
        return true;
    }

    /// <summary>Fallback cancellation when a Revive packet arrives without a resolved Entity reference.</summary>
    public static bool CancelByObjectId(int objectId)
    {
        if (objectId == 0)
            return false;
        bool removed = false;
        for (int i = QueuedDeaths.Count - 1; i >= 0; i--)
        {
            if (QueuedDeaths[i].ObjectId == objectId)
            {
                QueuedDeaths.RemoveAt(i);
                removed = true;
            }
        }
        return removed;
    }

    /// <summary>Clears all queued deaths on zone session disconnect / teardown.</summary>
    public static void Clear()
    {
        QueuedDeaths.Clear();
    }

    /// <summary>A projectile toward <paramref name="entity"/> landed: its queued death plays now.</summary>
    public static void Flush(Entity entity)
    {
        if (entity == null)
            return;
        int idx = IndexOfEntity(entity);
        if (idx < 0)
            return;
        if (HasInboundProjectile(entity))
            return; // another live projectile of the same volley is still flying at it
        Queued queued = QueuedDeaths[idx];
        QueuedDeaths.RemoveAt(idx);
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

        List<Queued> ready = null;
        for (int i = QueuedDeaths.Count - 1; i >= 0; i--)
        {
            Queued queued = QueuedDeaths[i];
            Entity entity = queued.Entity;
            if (entity != null && HasInboundProjectile(entity))
                continue;
            QueuedDeaths.RemoveAt(i);
            ready ??= new List<Queued>();
            ready.Add(queued);
        }
        if (ready == null)
            return;
        for (int i = 0; i < ready.Count; i++)
            PlayQueued(ready[i]);
    }

    static void PlayQueued(Queued queued)
    {
        Entity entity = queued.Entity;
        if (entity == null)
        {
            Debug.LogError("[PendingDeath] queued death dropped: entity destroyed source=" + queued.Source);
            return;
        }
        // Verify the entity is still active and valid in the world before replaying a deferred death.
        if (!entity.gameObject.activeInHierarchy)
            return;
        EntityActionVisual.PlayDeath(entity, queued.AlreadyCorpse);
    }

    static bool HasInboundProjectile(Entity entity)
    {
        IProjectileManager projectiles = ProjectilePacketServices.Projectiles;
        return projectiles != null && projectiles.HasInboundToward(entity);
    }
}
