using System.Security.Cryptography;
using UnityEngine;
using System.IO;

public partial class NewMoveToIntention : IntentionBase
{
    public NewMoveToIntention(PlayerStateMachine stateMachine) : base(stateMachine)
    {
    }

    public override void Enter(object arg0)
    {
        if (_stateMachine.State == PlayerState.DEAD)
            return;

        //move engine //0.1 default distance
        if (arg0 != null)
        {
            var moveToLocation = (CharMoveToLocationDto)arg0;
            Vector3 newPosition = moveToLocation.NewPosition;
            Vector3 oldPosition = moveToLocation.OldPosition;

           // Vector3 oldVector = new Vector3(oldPosition.x, PlayerController.Instance.transform.position.y, oldPosition.z);
            //Vector3 newVector = new Vector3(newPosition.x, PlayerController.Instance.transform.position.y, newPosition.z);


            //float distTest = VectorUtils.Distance2D(PlayerController.Instance.transform.position, oldVector);
            //PlayerController.Instance.transform.position = oldVector;
            //float distTest2 = VectorUtils.Distance2D(PlayerController.Instance.transform.position, oldVector);

            PlayerController player = ControllerPacketServices.Player;
            if (player == null)
                return;

            Entity local = DomainPacketServices.LocalPlayer;
            if (local?.Identity != null)
                DebugLineDraw.ShowDrawLineDebug(local.Identity.Id, oldPosition, newPosition, Color.red);

            float distToDest = VectorUtils.Distance2D(player.transform.position, newPosition);
            float packetSpan = VectorUtils.Distance2D(oldPosition, newPosition);

            //Debug.Log("NewMoveToIntention> to dict " + distTest + " original " + distTest2);

            // Only skip when the packet itself is a zero-length stop AND we are already there.
            // Approach MoveState can arrive while the transform still sits on the previous
            // PositionCorrection — treating that as "arrived" left run-anim with no locomotion.
            if (packetSpan <= 0.12f)
            {
                if (MoveTrace2972.Enabled)
                    MoveTrace2972Snapshot.Record(
                        "intention.move_to.zero_length",
                        "dist2d=" + distToDest.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
                L2PawnRange.ClearIgnoredPawn(DomainPacketServices.LocalPlayer);
                if (distToDest <= 0.12f)
                {
                    // Already on the stop cell, but a predicted click may still be queued (the pawn has not
                    // moved 0.12m yet): let the reconcile drop it when this stop answers that click or the
                    // hero is immobilized / sitting. It leaves the pawn where it stands.
                    LocalMovementReconcile.OnZeroLengthMoveState(newPosition);
                    StandIfSeatedUnlessServerSeated();
                    return;
                }

                LocalMovementReconcile.OnZeroLengthMoveState(oldPosition);
                StandIfSeatedUnlessServerSeated();
                return;
            }

            // Melee approach is a MoveToLocation onto the stop ring, which sits inside
            // the mob capsule. Ignoring that capsule is what keeps the run from scraping
            // to a walk. A ground click away from the target clears it again.
            IgnoreApproachPawn(newPosition);

            if (PlayerStatePacketServices.PlayerState.IsMoveToPawn) PlayerStatePacketServices.PlayerState.IsMoveToPawn = false;

            
            player.MoveToPoint(new MovementTarget(newPosition, 0.1f, DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.Running));
            if (MoveTrace2972.Enabled)
                MoveTrace2972Snapshot.Record(
                    "intention.move_to",
                    "span2d=" + packetSpan.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                    + " dist2d=" + distToDest.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            StartAnimMoveTo();
        }
    }

    private void StartAnimMoveTo()
    {
        PlayerState before = _stateMachine.State;
        bool runningFlag = DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.Running;

        if (_stateMachine.State == PlayerState.IDLE |
            _stateMachine.State == PlayerState.ATTACKING |
            _stateMachine.State == PlayerState.PHYSICAL_SKILLS |
            _stateMachine.State == PlayerState.MAGIC_SKILLS |
            _stateMachine.State == PlayerState.SITTING |
            _stateMachine.State == PlayerState.SIT_WAIT |
            _stateMachine.State == PlayerState.STANDING)
        {
            // Leaving combat/skills for locomotion — clear attack latch so WAIT_RETURN/ATK_WAIT don't stick.
            if (DomainPacketServices.LocalPlayer != null)
            {
                DomainPacketServices.LocalPlayer.IsAttack = false;
            }

            // Debug.Log(
                // $"[SS_CHARGE_SM] MoveTo.StartAnimMoveTo beforeState={before} " +
                // $"player.Running={runningFlag} → ChangeState(WALKING) + MOVE_TO");

            // Chase repath: the run already started. Dropping to WALKING replays the
            // 0.4s wind-up and the fighter slows down in front of the mob.
            PlayerController mover = ControllerPacketServices.Player;
            if (runningFlag && mover != null && mover.KeepsRunGait())
                _stateMachine.ChangeState(PlayerState.RUNNING);
            else
                _stateMachine.ChangeState(PlayerState.WALKING);
            if (MoveTrace2972.Enabled)
                MoveTrace2972Snapshot.Record(
                    "anim.move_start",
                    "before=" + before
                    + " keepsRun=" + (mover != null && mover.KeepsRunGait() ? 1 : 0));
            _stateMachine.NotifyEvent(Event.MOVE_TO);
        }
        else if (_stateMachine.State == PlayerState.RUNNING ||
                 _stateMachine.State == PlayerState.WALKING)
        {
            // Already locomoting — still re-fire MOVE_TO so RUN/WALK anim restarts
            // if ATK_WAIT / attack end left the animator on wait while state stayed RUNNING.
            // Debug.Log(
                // $"[SS_CHARGE_SM] MoveTo.StartAnimMoveTo beforeState={before} " +
                // $"player.Running={runningFlag} → keep state, re-Notify MOVE_TO (refresh anim)");

            if (MoveTrace2972.Enabled)
                MoveTrace2972Snapshot.Record("anim.move_refresh", "before=" + before);
            _stateMachine.NotifyEvent(Event.MOVE_TO);
        }
        else
        {
            if (MoveTrace2972.Enabled)
                MoveTrace2972Snapshot.Record("anim.move_skip", "before=" + before);
        }
    }

    static void IgnoreApproachPawn(Vector3 dest)
    {
        Entity local = DomainPacketServices.LocalPlayer;
        if (local == null)
            return;
        Entity pawn = local.Target != null ? local.Target.GetComponent<Entity>() : null;
        if (pawn == null)
            pawn = EntityPawnLookup.ResolvePawn(local, dest);
        float near = VectorUtils.ConvertL2UuToMeters(L2PawnRange.AdjustSkipUu);
        if (pawn != null && pawn.transform != null
            && VectorUtils.Distance2D(dest, pawn.transform.position) <= near)
            L2PawnRange.IgnorePawnCollision(local, pawn);
        else
            L2PawnRange.ClearIgnoredPawn(local);
    }
}
