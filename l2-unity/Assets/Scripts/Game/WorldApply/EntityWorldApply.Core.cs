using UnityEngine;

public abstract partial class EntityWorldApply
{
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
        // A live yaw drive would step the pawn back toward its old target next LateUpdate.
        if (heading >= 0)
        {
            L2PawnYawDrive drive = entity.GetComponent<L2PawnYawDrive>();
            if (drive != null)
                drive.Stop();
        }

        CharacterController cc = entity.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
            cc.enabled = false;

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
        if (snapPosition)
            entity.transform.position = position;

        if (heading >= 0)
        {
            float yaw = VectorUtils.HeadingToUnityQuaternionForNpc(heading);
            entity.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (entity.Identity != null)
            {
                entity.Identity.OrigHeading = yaw;
                entity.Identity.Heading = Quaternion.Euler(0f, yaw, 0f);
                // Server StopRotation is a one-shot snap; drop any client glue that would track a pawn afterward (#2550).
                if (entity is NpcEntity)
                    CombatPacketServices.Facing?.EndFollow(entity.Identity.Id, "server-heading-snap");
            }
        }
        if (cc != null)
            cc.enabled = true;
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
