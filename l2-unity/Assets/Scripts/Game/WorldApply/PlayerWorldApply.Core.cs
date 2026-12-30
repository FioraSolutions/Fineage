using UnityEngine;

public sealed partial class PlayerWorldApply : EntityWorldApply
{
    public override void OnMoveTo(Entity entity, Vector3 destination, Vector3 current, CharMoveToLocationDto dto)
    {
        if (entity != null && entity.IsDead())
            return;

        if (MoveTrace2972.Enabled && entity == DomainPacketServices.LocalPlayer)
        {
            float span = VectorUtils.Distance2D(dto.OldPosition, dto.NewPosition);
            float dist = VectorUtils.Distance2D(current, destination);
            MoveTrace2972Snapshot.Record(
                "recv.MoveState",
                "span2d=" + span.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                + " dist2d=" + dist.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }

        // A real server leg answers the outstanding click; a later zero-length stop is then not its refusal.
        if (VectorUtils.Distance2D(current, destination) > LocalMovementReconcile.ZeroLengthStopMeters)
            LocalMovementReconcile.NoteServerMoveLeg();

        // Same posture interrupt as remote moves (EntityActionMove.Enter) — but not for a zero-length stop
        // while the zone keeps the hero seated: a click refused while sitting must leave the hero sitting.
        bool zeroLengthStop = VectorUtils.Distance2D(current, destination) <= LocalMovementReconcile.ZeroLengthStopMeters;
        if (!zeroLengthStop || !LocalMovementReconcile.IsSeatedByServer(entity))
            EntityActionVisual.ClearSitPose(entity);
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_MOVE_TO, dto);
    }

    public override void OnPositionCorrection(Entity entity, Vector3 position, int heading = -1)
    {
        if (CombatTrace.Enabled && entity != null)
        {
            Vector3 from = VectorUtils.ConvertPosUnityToL2j(entity.transform.position);
            Vector3 to = VectorUtils.ConvertPosUnityToL2j(position);
            CombatTrace.Write("pos.correct",
                "id=" + (entity.Identity != null ? entity.Identity.Id : 0) +
                " from=" + Mathf.RoundToInt(from.x) + "," + Mathf.RoundToInt(from.y) + "," + Mathf.RoundToInt(from.z) +
                " to=" + Mathf.RoundToInt(to.x) + "," + Mathf.RoundToInt(to.y) + "," + Mathf.RoundToInt(to.z) +
                " drift=" + Vector2.Distance(new Vector2(from.x, from.y), new Vector2(to.x, to.y)).ToString("F0") +
                " heading=" + heading);
        }
        if (MoveTrace2972.Enabled && entity == DomainPacketServices.LocalPlayer)
        {
            Vector3 from = VectorUtils.ConvertPosUnityToL2j(entity.transform.position);
            Vector3 to = VectorUtils.ConvertPosUnityToL2j(position);
            float drift = Vector2.Distance(new Vector2(from.x, from.y), new Vector2(to.x, to.y));
            MoveTrace2972Snapshot.Record(
                "recv.PositionCorrection",
                "drift2d=" + drift.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + " heading=" + heading);
        }
        Vector3 beforeSnap = entity.transform.position;
        SnapTransform(entity, position, heading);
        LocalMovementReconcile.AfterAuthorityPositionSnap(entity, beforeSnap, position, heading);
    }

    public override void OnStopMove(Entity entity, StopMoveDto dto)
    {
        if (PlayerStatePacketServices.PlayerState == null || PlayerStatePacketServices.PlayerState.State == PlayerState.DEAD)
            return;

        if (MoveTrace2972.Enabled && entity == DomainPacketServices.LocalPlayer)
            MoveTrace2972Snapshot.Record("recv.StopMove");

        if (!entity.GetDead())
            PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_STOP_MOVE, dto);
    }

    public override void OnMoveToPawn(Entity entity, MoveToPawnDto dto)
    {
        if (entity != null && entity.IsDead())
            return;

        if (MoveTrace2972.Enabled && entity == DomainPacketServices.LocalPlayer)
        {
            MoveTrace2972.Record(
                "recv.MoveToPawn",
                "tgtObj=" + dto.TarObjid
                + " dist=" + dto.Distance.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
        }

        // Same posture interrupt as OnMoveTo and remote moves (EntityActionMove.Enter).
        EntityActionVisual.ClearSitPose(entity);
        PlayerController controller = entity.GetComponent<PlayerController>();
        if (controller != null)
            controller.InitMoveToPawn(dto);
    }

    public override void OnDie(Entity entity, DieDto dto)
    {
        // A real death supersedes any held Fake Death pose (Mobius Player.doDie → stopFakeDeath).
        EntityActionVisual.ClearFakeDeathPose(entity);
        EntityActionVisual.ClearSitPose(entity);
        entity.SetDead(true);
        if (EntityActionPacketServices.Actions != null)
            EntityActionPacketServices.Actions.Die(entity);
        if (PlayerStatePacketServices.PlayerState != null)
            PlayerStatePacketServices.PlayerState.ChangeIntention(Intention.INTENTION_DEAD, dto);
    }

    public override void OnRevive(Entity entity, ReviveDto dto)
    {
        EntityActionPendingDeath.Cancel(entity);
        EntityActionVisual.ClearFakeDeathPose(entity);
        EntityActionVisual.ClearSitPose(entity);
        entity.SetDead(false);
        DeadWindow dead = ControllerPacketServices.Dead;
        if (dead != null)
            dead.HideWindow();
        if (PlayerStatePacketServices.PlayerState != null)
        {
            PlayerStatePacketServices.PlayerState.ChangeState(PlayerState.REBIRTH);
            PlayerStatePacketServices.PlayerState.NotifyEvent(Event.REBIRTH);
        }
    }
}
