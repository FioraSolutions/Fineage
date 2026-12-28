using UnityEngine;

public static class CompositeEffectUtilities
{
    public static float ResolveSpawnDelay(
        CompositePartSpawnTiming timing,
        MagicCastData castData,
        float hitLeadSeconds = 0f)
    {
        if (castData == null)
        {
            return 0f;
        }

        switch (timing)
        {
            case CompositePartSpawnTiming.OnServerShootTime:
                return Mathf.Max(0f, castData.serverTimeToShoot);
            case CompositePartSpawnTiming.OnFlightTimeElapsed:
                return Mathf.Max(0f, castData.FlightTime);
            case CompositePartSpawnTiming.OnHitTime:
                return Mathf.Max(0f, castData.HitTime - Mathf.Max(0f, hitLeadSeconds));
            case CompositePartSpawnTiming.OnHitCollider:
                // Spawned by runtime collider-hit event, not by time delay.
                return float.PositiveInfinity;
            case CompositePartSpawnTiming.OnAnimationShoot:
                return float.PositiveInfinity;
            default:
                return 0f;
        }
    }

    public static Vector3 ResolveSpawnPosition(Transform resolvedTransform, Vector3 resolvedWorldPosition, Vector3 positionOffset)
    {
        if (resolvedTransform != null)
        {
            // Attachment world anchor (e.g. pelvis, controller center) often differs from the follow pivot (entity root).
            // Apply offset in follow-transform local space without dropping the anchor.
            Vector3 local = resolvedTransform.InverseTransformPoint(resolvedWorldPosition) + positionOffset;
            return resolvedTransform.TransformPoint(local);
        }

        return resolvedWorldPosition + positionOffset;
    }

    /// <summary>
    /// V2 part spawn: authored offsets in follow-local space; optional world-space additive when <paramref name="spawnOffsetLocal"/> is false.
    /// Alias-table offsets are always applied in follow-bone local space (matches abnormal AVE attach).
    /// </summary>
    public static Vector3 ResolveV2PartSpawnPosition(
        Transform followTransform,
        Vector3 anchorWorldPosition,
        Vector3 spawnOffset,
        bool spawnOffsetLocal,
        Vector3 boneAliasLocalOffset)
    {
        Vector3 localOnBone = boneAliasLocalOffset;
        if (spawnOffsetLocal)
            localOnBone += spawnOffset;
        Vector3 world = ResolveSpawnPosition(followTransform, anchorWorldPosition, localOnBone);
        if (!spawnOffsetLocal && spawnOffset != Vector3.zero)
            world += spawnOffset;
        return world;
    }

    public static Quaternion ResolveSpawnRotation(bool inheritRotation, Transform resolvedTransform)
    {
        return inheritRotation && resolvedTransform != null
            ? resolvedTransform.rotation
            : Quaternion.identity;
    }

    public static EffectResolveContext BuildContext(Transform owner, MagicCastData castData)
    {
        EffectResolveContext context = new EffectResolveContext();
        context.CastData = castData;

        if (owner != null)
        {
            context.CasterTransform = owner;
        }

        Entity casterEntity = owner != null ? owner.GetComponentInParent<Entity>() : null;
        if (casterEntity != null)
        {
            context.CasterEntity = casterEntity;
            context.CasterUserId = casterEntity.Identity != null ? casterEntity.Identity.Id : 0;

            int resolvedTargetId = 0;
            if (castData != null && castData.TargetObjectId > 0)
            {
                resolvedTargetId = castData.TargetObjectId;
            }
            else if (casterEntity.TargetId > 0)
            {
                resolvedTargetId = casterEntity.TargetId;
            }

            World world = WorldApplyPacketServices.GameWorld;
            if (resolvedTargetId > 0 && world != null)
            {
                Entity targetEntity = world.GetEntityNoLockSync(resolvedTargetId);
                if (targetEntity != null)
                {
                    context.TargetEntity = targetEntity;
                    context.TargetUserId = targetEntity.Identity != null
                        ? targetEntity.Identity.Id
                        : resolvedTargetId;
                    context.TargetTransform = targetEntity.transform;
                }
            }
        }

        if (SkillCastVisualTag.TryPeekStarting(out int startingCaster, out ulong startingGeneration) &&
            (context.CasterUserId <= 0 || context.CasterUserId == startingCaster))
        {
            if (context.CasterUserId <= 0)
                context.CasterUserId = startingCaster;
            context.CastGeneration = startingGeneration;
        }
        else if (owner != null &&
                 SkillCastVisualTag.TryGetCast(owner.gameObject, out int tagCaster, out ulong tagGeneration) &&
                 (context.CasterUserId <= 0 || context.CasterUserId == tagCaster))
        {
            if (context.CasterUserId <= 0)
                context.CasterUserId = tagCaster;
            context.CastGeneration = tagGeneration;
        }

        return context;
    }

    public static EffectResolveContext RebuildPreservingHit(
        EffectResolveContext previous,
        Transform owner,
        MagicCastData castData)
    {
        bool hadHitPoint = previous != null && previous.HasHitPoint;
        Vector3 hitPoint = hadHitPoint ? previous.HitPoint : Vector3.zero;
        bool hadHitDirection = previous != null && previous.HasHitDirection;
        Vector3 hitDirection = hadHitDirection ? previous.HitDirection : Vector3.forward;

        EffectResolveContext context = BuildContext(owner, castData);
        if (previous != null && previous.CastGeneration != 0)
            context.CastGeneration = previous.CastGeneration;
        if (hadHitPoint)
        {
            context.HasHitPoint = true;
            context.HitPoint = hitPoint;
        }

        if (hadHitDirection)
        {
            context.HasHitDirection = true;
            context.HitDirection = hitDirection;
        }

        return context;
    }

    public static void ApplyImpactHit(
        EffectResolveContext context,
        Vector3 hitPoint,
        Vector3 hitDirection)
    {
        if (context == null)
        {
            return;
        }

        Vector3 flat = hitDirection;
        flat.y = 0f;
        context.HasHitPoint = true;
        context.HitPoint = hitPoint;
        if (flat.sqrMagnitude > 0.0001f)
        {
            context.HasHitDirection = true;
            context.HitDirection = flat.normalized;
        }
    }
}

