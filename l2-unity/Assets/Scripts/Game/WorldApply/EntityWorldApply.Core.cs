using UnityEngine;

public abstract partial class EntityWorldApply
{
    static readonly L2PawnYaw PawnYaw = new L2PawnYaw();

    public virtual void OnMoveTo(Entity entity, Vector3 destination, Vector3 current, CharMoveToLocationDto dto)
    {
    }

    /// <summary>
    /// Mobius <c>StopRotation</c> rides on PositionCorrection: when <paramref name="heading"/> is a real L2 heading
    /// (0..65535) the pawn must face it, not only move. <c>-1</c> means "position only" (ValidatePosition drift).
    /// </summary>
    public virtual void OnPositionCorrection(Entity entity, Vector3 position, int heading = -1)
    {
        SnapTransform(entity, position, heading);
    }

    public static void SnapTransform(Entity entity, Vector3 position, int heading = -1)
    {
        if (entity == null)
            return;

        // Heading-only turns (Mobius StopRotation / Bluff) reuse this packet with the pawn's
        // current server cell. Snapping that cell over the client's grounded pose looks like a toss.
        bool snapPosition = true;
        if (heading >= 0)
        {
            Vector3 delta = position - entity.transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= 0.4f * 0.4f)
                snapPosition = false;
        }

        Quaternion rotation = entity.transform.rotation;
        if (snapPosition)
        {
            if (entity is PlayerEntity || entity is UserEntity)
            {
                PawnGroundingAuthority.ApplyAuthorityGroundedPose(entity, position, rotation);
            }
            else if (entity.Identity != null && !PawnGroundingAuthority.ExemptFromWalkGroundClamp(entity))
            {
                PawnGroundingAuthority.GroundResolveResult resolved = PawnGroundingAuthority.ResolveWalkRoot(
                    entity.Identity,
                    position,
                    entity.transform.position.y,
                    entity,
                    null,
                    PawnGroundingAuthority.GroundingWirePolicy.DeckAnchorWins);
                entity.Identity.SetServerPosition(resolved.ReplicatedServer);
                entity.Identity.Position = resolved.Root;
                PawnGroundingAuthority.ApplyGroundedPose(entity.gameObject, resolved.Root, rotation);
            }
            else
                PawnGroundingAuthority.ApplyGroundedPose(entity.gameObject, position, rotation);
        }

        if (heading >= 0)
        {
            float yaw = VectorUtils.HeadingToUnityQuaternionForNpc(heading);
            if (snapPosition)
            {
                L2PawnYawDrive drive = entity.GetComponent<L2PawnYawDrive>();
                if (drive != null)
                    drive.Stop();
                entity.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                PawnYaw.RequestYaw(entity.transform, yaw, L2PawnYaw.RotationRateYaw);
            }

            if (entity.Identity != null)
            {
                entity.Identity.OrigHeading = yaw;
                entity.Identity.Heading = Quaternion.Euler(0f, yaw, 0f);
                // Server StopRotation is a one-shot turn; drop any client glue that would track a pawn afterward (#2550).
                if (entity is NpcEntity)
                    CombatPacketServices.Facing?.EndFollow(entity.Identity.Id, "server-heading-snap");
            }
        }
    }

    public virtual void OnStopMove(Entity entity, StopMoveDto dto)
    {
    }

    public virtual void OnMoveToPawn(Entity entity, MoveToPawnDto dto)
    {
    }

    public virtual void OnDie(Entity entity, DieDto dto)
    {
    }

    public virtual void OnRevive(Entity entity, ReviveDto dto)
    {
    }
}