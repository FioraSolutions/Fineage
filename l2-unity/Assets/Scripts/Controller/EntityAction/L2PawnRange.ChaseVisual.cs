using UnityEngine;

public sealed partial class L2PawnRange
{
    /// <summary>
    /// Mobius often sends chase <c>MoveState</c> / melee <c>AttackState</c> while the client's
    /// creature is still at the last visual cell. Horizontal snaps to those wire cells look like
    /// a teleport; keep interpolating until locomotion catches up or the wire is not ahead on approach.
    /// </summary>
    public static bool ShouldPreserveHorizontalChaseVisual(Entity entity, Vector3 wirePos, Entity approachTarget)
    {
        if (entity == null || entity is PlayerEntity)
            return false;

        bool translating = EntityActionVisual.IsEntityTranslating(entity);
        if (approachTarget == null)
            return translating;

        if (!WireLeadsApproachVisual(entity, wirePos, approachTarget))
            return false;

        return translating || entity.ActionSlot.Action == EntityActionKind.Move;
    }

    internal static bool WireLeadsApproachVisual(Entity entity, Vector3 wirePos, Entity approachTarget)
    {
        if (entity == null || approachTarget == null)
            return false;

        float visualToTarget = VectorUtils.Distance2D(
            entity.transform.position,
            approachTarget.transform.position);
        float wireToTarget = VectorUtils.Distance2D(
            wirePos,
            approachTarget.transform.position);
        return wireToTarget < visualToTarget - 0.05f;
    }

    static bool TryApplyHorizontalPreservingGroundSnap(Entity entity, Vector3 packetPos)
    {
        if (entity == null)
            return false;

        Vector3 feet = entity.transform.position;
        PawnGroundingAuthority.GroundResolveResult grounded =
            PawnGroundingAuthority.ResolveWalkRoot(
                entity.Identity,
                feet,
                feet.y,
                entity);
        Vector3 yOnly = feet;
        yOnly.y = grounded.Root.y;
        EntitySpawnShared.ApplyGroundedTransform(entity.gameObject, yOnly, entity.transform.rotation);
        PawnGroundingAuthority.MaybeLogWireGroundMismatch(
            entity.Identity, packetPos, grounded.Root, grounded.WalkableFound);
        return true;
    }
}