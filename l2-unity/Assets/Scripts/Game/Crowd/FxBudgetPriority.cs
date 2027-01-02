/// <summary>Priority FX owners: local player, owned summons/pets, current target, anyone attacking the local player (#2975 / step 17).</summary>
public static class FxBudgetPriority
{
    /// <summary>Pawn spawned for the local player (summon / servitor / pet). Same client policy as charge SFX hear-range.</summary>
    public static bool IsLocallyOwnedPawn(int entityId)
    {
        if (entityId <= 0 || ControllerPacketServices.GameWorld == null)
            return false;

        Entity entity = ControllerPacketServices.GameWorld.GetEntityNoLockSync(entityId);
        return entity != null && entity.Identity != null && entity.Identity.Owned;
    }

    public static bool IsHighPriorityCaster(int casterEntityId, int skillTargetObjectId)
    {
        if (casterEntityId <= 0)
            return true;

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null || local.Identity == null)
            return true;

        int localId = local.Identity.Id;
        if (casterEntityId == localId)
            return true;

        if (IsLocallyOwnedPawn(casterEntityId))
            return true;

        if (skillTargetObjectId > 0 && skillTargetObjectId == localId)
            return true;

        if (local.TargetId > 0 && casterEntityId == local.TargetId)
            return true;

        if (skillTargetObjectId > 0 && skillTargetObjectId == local.TargetId)
            return true;

        if (casterEntityId > 0 && IsCasterAttackingLocalPlayer(casterEntityId, localId))
            return true;

        return false;
    }

    static bool IsCasterAttackingLocalPlayer(int casterEntityId, int localPlayerObjectId)
    {
        if (ControllerPacketServices.GameWorld == null)
            return false;

        Entity caster = ControllerPacketServices.GameWorld.GetEntityNoLockSync(casterEntityId);
        return caster != null && caster.TargetId == localPlayerObjectId;
    }
}