using UnityEngine;

public sealed partial class L2PawnRange
{
    /// <summary>
    /// Mobius often sends chase <c>MoveState</c> / melee <c>AttackState</c> while the client's
    /// creature is still at the last visual cell. Horizontal snaps to those wire cells look like
    /// a teleport; keep interpolating until locomotion catches up or the wire is not ahead on approach.
    /// Beyond <see cref="ChaseVisualMaxWarpUu"/> the packet is treated as a warp and always snaps.
    /// </summary>
    public static bool ShouldPreserveHorizontalChaseVisual(Entity entity, Vector3 wirePos, Entity approachTarget)
    {
        if (entity == null || entity is PlayerEntity)
            return false;

        if (ExceedsChaseVisualWarpThreshold(entity, wirePos))
            return false;

        if (approachTarget != null && !IsValidApproachTarget(approachTarget))
            return false;

        bool translating = EntityActionVisual.IsEntityTranslating(entity);
        if (approachTarget == null)
            return translating;

        if (!WireLeadsApproachVisual(entity, wirePos, approachTarget))
            return false;

        return translating || entity.ActionSlot.Action == EntityActionKind.Move;
    }

    public static bool ExceedsChaseVisualWarpThreshold(Entity entity, Vector3 wirePos)
    {
        if (entity == null)
            return true;

        float warpM = VectorUtils.ConvertL2UuToMeters(ChaseVisualMaxWarpUu);
        return VectorUtils.Distance2D(entity.transform.position, wirePos) > warpM;
    }

    internal static bool IsValidApproachTarget(Entity approachTarget)
    {
        if (approachTarget == null)
            return false;
        if (approachTarget.IsDead())
            return false;
        GameObject go = approachTarget.gameObject;
        if (go == null || !go.activeInHierarchy)
            return false;
        return approachTarget.transform != null;
    }

    internal static bool WireLeadsApproachVisual(Entity entity, Vector3 wirePos, Entity approachTarget)
    {
        if (entity == null || !IsValidApproachTarget(approachTarget))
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
        if (entity.Identity != null)
        {
            // Server cell is on Identity via SetServerPosition; Position tracks the grounded visual
            // root so gravity / probe code does not read wire XZ while the transform is chasing.
            entity.Identity.Position = grounded.Root;
        }

        PawnGroundingAuthority.MaybeLogWireGroundMismatch(
            entity.Identity, packetPos, grounded.Root, grounded.WalkableFound);
        return true;
    }
}