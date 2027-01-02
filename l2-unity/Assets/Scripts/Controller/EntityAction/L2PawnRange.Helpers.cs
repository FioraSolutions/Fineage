using System;
using UnityEngine;

public sealed partial class L2PawnRange
{
    public static bool HasReachedPawnDist(Entity entity)
    {
        if (entity == null)
            return false;
        Entity pawn = EntityPawnLookup.PawnOf(entity);
        float dist = entity.ActionSlot.PawnDist;
        if (pawn == null || dist <= 0.01f)
            return false;
        return VectorUtils.Distance2D(entity.transform.position, pawn.transform.position) <= dist + 0.12f;
    }

    public static void IgnorePawnCollision(Entity mover, Entity pawn)
    {
        ClearIgnoredPawn(mover);
        if (mover == null || pawn == null)
            return;
        IgnoreBetween(mover, pawn, true);
        mover.ActionSlot.CollisionPawn = pawn;
    }

    public static void ClearIgnoredPawn(Entity mover)
    {
        if (mover == null || mover.ActionSlot == null)
            return;
        Entity pawn = mover.ActionSlot.CollisionPawn;
        if (pawn == null)
            return;
        IgnoreBetween(mover, pawn, false);
        mover.ActionSlot.CollisionPawn = null;
    }

    /// <summary>
    /// Non-local pawns only (<see cref="PlayerEntity"/> returns early). Chase preservation applies to
    /// world creatures interpolating toward a wire cell, not to remote player pawns.
    /// </summary>
    public static bool ShouldPreserveChaseVisual(Entity entity, Vector3 wirePos, float legMeters = -1f)
    {
        if (entity == null || entity is PlayerEntity || entity is UserEntity)
            return false;
        if (!EntityActionVisual.UsesCreatureAnim(entity))
            return false;

        float drift = VectorUtils.Distance2D(entity.transform.position, wirePos);
        if (drift <= AdjustSkipMetersStatic())
            return false;
        if (drift > ChaseVisualMaxDriftMetersStatic())
            return false;
        if (legMeters >= 0f && legMeters < ChaseVisualMinLegMeters)
            return false;
        return true;
    }

    public static bool TrySnapUserToPacket(Entity entity, Vector3 packetPos, string reason) =>
        TrySnapUserToPacket(entity, packetPos, reason, preserveVisualWhenFar: false);

    /// <param name="preserveVisualWhenFar">
    /// When true, keep horizontal pose for chasing world creatures and reconcile Y under the current XZ
    /// via walk-mesh grounding (not the distant wire cell height).
    /// </param>
    public static bool TrySnapUserToPacket(
        Entity entity,
        Vector3 packetPos,
        string reason,
        bool preserveVisualWhenFar)
    {
        if (entity == null || entity is PlayerEntity)
            return false;

        float skipM = AdjustSkipMetersStatic();
        float d = VectorUtils.Distance2D(entity.transform.position, packetPos);
        bool farMoved = d > skipM;

        Vector3 from = entity.transform.position;
        PawnGroundingAuthority.GroundResolveResult resolved =
            PawnGroundingAuthority.ResolveWalkRoot(
                entity.Identity,
                packetPos,
                entity.transform.position.y,
                entity);
        PawnGroundingAuthority.MaybeLogWireGroundMismatch(
            entity.Identity, packetPos, resolved.Root, resolved.WalkableFound);
        entity.Identity.SetServerPosition(resolved.ReplicatedServer);
        if (resolved.WalkableFound && (!farMoved || !preserveVisualWhenFar))
            entity.Identity.Position = resolved.Root;

        float transformDrift = Mathf.Abs(entity.transform.position.y - resolved.Root.y);
        float wireHeightDrift = Mathf.Abs(packetPos.y - resolved.Root.y);
        if (!farMoved && transformDrift <= 0.05f && wireHeightDrift <= 0.05f)
            return false;

        if (!farMoved || preserveVisualWhenFar)
        {
            Vector3 yOnly = entity.transform.position;
            Vector3 at = entity.transform.position;
            PawnGroundingAuthority.GroundResolveResult localGround =
                PawnGroundingAuthority.ResolveWalkRoot(
                    entity.Identity,
                    at,
                    at.y,
                    entity);
            if (localGround.WalkableFound)
                yOnly.y = localGround.Root.y;
            EntitySpawnShared.ApplyGroundedTransform(entity.gameObject, yOnly, entity.transform.rotation);
            return transformDrift > 0.05f || wireHeightDrift > 0.05f;
        }

        EntitySpawnShared.ApplyGroundedTransform(entity.gameObject, resolved.Root, entity.transform.rotation);
        // EntityActionCombatLog.LogGap(entity, "SNAP " + reason, EntityPawnLookup.PawnOf(entity),
            // " snapD=" + d.ToString("F2") +
            // " from=" + EntityActionCombatLog.Vec(from) +
            // " to=" + EntityActionCombatLog.Vec(grounded));
        return true;
    }

    static void IgnoreBetween(Entity a, Entity b, bool ignore)
    {
        if (a == null || b == null)
            return;

        CharacterController[] movers = a.GetComponentsInChildren<CharacterController>(true);
        CharacterController[] pawns = b.GetComponentsInChildren<CharacterController>(true);
        for (int i = 0; i < movers.Length; i++)
        {
            if (movers[i] == null)
                continue;
            for (int j = 0; j < pawns.Length; j++)
            {
                if (pawns[j] == null)
                    continue;
                Physics.IgnoreCollision(movers[i], pawns[j], ignore);
            }
        }
    }
}