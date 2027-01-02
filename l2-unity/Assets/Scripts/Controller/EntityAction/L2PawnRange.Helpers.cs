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

    public static bool TrySnapUserToPacket(Entity entity, Vector3 packetPos, string reason)
    {
        if (entity == null || entity is PlayerEntity)
            return false;

        float skipM = VectorUtils.ConvertL2UuToMeters(AdjustSkipUu);
        float d = VectorUtils.Distance2D(entity.transform.position, packetPos);
        bool farMoved = d > skipM;

        PawnGroundingAuthority.GroundResolveResult resolved =
            PawnGroundingAuthority.ResolveWalkRoot(
                entity.Identity,
                packetPos,
                entity.transform.position.y,
                entity);
        PawnGroundingAuthority.MaybeLogWireGroundMismatch(
            entity.Identity, packetPos, resolved.Root, resolved.WalkableFound);
        entity.Identity.SetServerPosition(resolved.ReplicatedServer);
        if (resolved.WalkableFound)
            entity.Identity.Position = resolved.Root;

        Vector3 at = entity.transform.position;
        float groundY = resolved.Root.y;
        if (farMoved)
        {
            // Interlude AdjustPawnLocation: >200 UU on move/attack/skill wire hints updates server
            // authority but does not hard-teleport remote pawns (#3179). PositionCorrection is
            // the explicit horizontal snap channel.
            PawnGroundingAuthority.GroundResolveResult localGround =
                PawnGroundingAuthority.ResolveWalkRoot(
                    entity.Identity,
                    new Vector3(at.x, packetPos.y, at.z),
                    at.y,
                    entity);
            if (localGround.WalkableFound)
                groundY = localGround.Root.y;
        }

        float transformDrift = Mathf.Abs(at.y - groundY);
        float wireHeightDrift = Mathf.Abs(packetPos.y - groundY);
        if (!farMoved && transformDrift <= 0.05f && wireHeightDrift <= 0.05f)
            return false;

        if (farMoved && transformDrift <= 0.05f)
            return false;

        Vector3 yOnly = at;
        yOnly.y = groundY;
        EntitySpawnShared.ApplyGroundedTransform(entity.gameObject, yOnly, entity.transform.rotation);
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
