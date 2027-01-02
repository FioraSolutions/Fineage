using UnityEngine;

/// <summary>
/// Ephemeral world FX (hit sparks, cast flashes, level-up pillar) follow pawn <em>draw</em> tiers only — not hear range (#2971).
/// Long abnormal/buff art uses <see cref="EntityAbnormalVisuals"/>, not this gate.
/// </summary>
public static class WorldShortEffectVisibility
{
    /// <summary>Unknown roster ids stay visible for FX (never treated as culled).</summary>
    public static bool IsEntityDrawVisible(int entityId)
    {
        if (entityId == 0)
            return true;
        return VisibilityTierRegistry.GetTier(entityId) != CrowdDetailTier.TCulled;
    }

    public static bool ShouldShowImpactOnTarget(int targetEntityId)
    {
        if (targetEntityId != 0)
            return IsEntityDrawVisible(targetEntityId);
        return true;
    }

    public static bool ShouldShowOnCaster(int casterEntityId)
    {
        if (FxBudgetPriority.IsLocallyOwnedPawn(casterEntityId))
            return true;
        return IsEntityDrawVisible(casterEntityId);
    }

    /// <summary>Cast channel / flying skill art: show when either end of the interaction is drawn.</summary>
    public static bool ShouldShowCastOrProjectile(int casterEntityId, int targetEntityId)
    {
        if (casterEntityId == 0 && targetEntityId == 0)
            return true;
        return (casterEntityId != 0 && IsEntityDrawVisible(casterEntityId))
            || (targetEntityId != 0 && IsEntityDrawVisible(targetEntityId));
    }

    /// <summary>Item drops and other anchor-only spawns with no entity id.</summary>
    public static bool ShouldShowAtWorldPosition(Vector3 worldPosition)
    {
        if (!VisibilityDistanceOrigin.TryGetDrawDistanceOrigin(out Vector3 listener))
            return true;
        Vector3 d = worldPosition - listener;
        d.y = 0f;
        float draw = InterludeVisibilityOptions.PawnDrawDistanceMeters;
        return d.sqrMagnitude <= draw * draw;
    }

    /// <summary>
    /// <see cref="EffectManager.PlayEffect"/> callers (#2971 inventory): level-up, item bursts, weapon charge flashes.
    /// Everything else on PlayEffect is treated as ephemeral unless explicitly exempted later.
    /// </summary>
    public static bool ShouldShowEphemeralPlayEffect(int effectId, Transform target)
    {
        if (effectId == (int)SpecialSkillType.LevelUp)
            return ShouldShowOnCaster(ResolveEntityId(target));

        if (effectId == ItemDropPresentationIds.LandBurstEffectId
            || effectId == ItemDropPresentationIds.PickupBurstEffectId)
        {
            return ShouldShowAtWorldPosition(target != null ? target.position : Vector3.zero);
        }

        // Weapon soulshot/charge flashes parent under Gear / caster pawn.
        if (target != null && target.GetComponentInParent<Gear>() != null)
            return ShouldShowOnCaster(ResolveEntityId(target));

        return ShouldShowAtWorldPosition(target != null ? target.position : Vector3.zero);
    }

    static int ResolveEntityId(Transform target)
    {
        if (target == null)
            return 0;
        Entity entity = target.GetComponentInParent<Entity>();
        return entity != null && entity.Identity != null ? entity.Identity.Id : 0;
    }
}