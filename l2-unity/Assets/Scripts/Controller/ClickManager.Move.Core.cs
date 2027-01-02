using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ClickManager
{
    public void OnClickToMove(RaycastHit hit)
    {
        if (ConnectionHealth.BlocksActions)
            return;
        if (MagicSkillPresentation.IsLocalCastLocked)
        {
            return;
        }

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        _lastClickPosition = hit.point;

        StopFollow();
        // Mobius PlayerAI.setIntentionMoveTo while isAttackingNow(): the server saves the move and replays it at the
        // swing end, so the click is sent but the pawn must not run (and cut the swing animation) in the meantime.
        // The server's MoveState at the swing end starts the run.
        if (PlayerSwingSequence.IsSwinging)
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("move.deferred", "reason=swing dest=" + _lastClickPosition);
        }
        else
        {
            PredictLocalMoveTo(_lastClickPosition);
        }
        SendPacketMoveToLocation(_lastClickPosition);

        if (Targets != null)
        {
            Targets.ClearAttackTarget();
        }

        float angle = Vector3.Angle(hit.normal, Vector3.up);
        if (angle < 85f)
        {
            PlaceLocator(_lastClickPosition);
        }
        else
        {
            HideLocator();
        }
    }

    private void StopFollow()
    {
        if (PlayerStatePacketServices.PlayerState == null)
        {
            return;
        }

        PlayerStatePacketServices.PlayerState.Follow = null;
        PlayerStatePacketServices.PlayerState.IsMoveToPawn = false;
    }

    private void SendPacketMoveToLocation(Vector3 lastClickPosition)
    {
        IZoneTransport game = ZoneCommands.Transport;
        if (game == null)
            return;

        if (!TryResolveMoveOrigin(out Vector3 from))
            return;

        ZoneCommands.Send(new MoveToCommand(from, lastClickPosition));
    }

    /// <summary>
    /// Interlude starts locomotion on click; server MoveState corrects later.
    /// </summary>
    void PredictLocalMoveTo(Vector3 destination)
    {
        PlayerController player = ControllerPacketServices.Player;
        Entity local = DomainPacketServices.LocalPlayer;
        PlayerStateMachine state = PlayerStatePacketServices.PlayerState;
        if (player == null || local == null || state == null)
            return;

        // The zone refuses moves while crowd-controlled (petrification / TURN_STONE, stun, sleep, paralyze, root)
        // or sitting and answers with a position correction; do not start a predicted run the server will reject.
        // The click is still sent by OnClickToMove.
        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        int objectId = local.Identity != null ? local.Identity.Id : 0;
        Vector3 from = player.transform.position;
        LocalMovementReconcile.NoteLocalMovePrediction(from);
        int moveSerial = LocalMovementReconcile.CurrentLocalMoveSerial;
        bool running = local.Running;
        if (PlayerWyvernFlightMovement.SkipGeodataPathPrediction)
        {
            player.MoveToPoint(new MovementTarget(destination, MovementTarget.PointArrivalMeters, running));
        }
        else if (_pathFinder != null)
        {
            _pathFinder.BeginLocalPredictedMove(from, destination, running, moveSerial);
        }
        else
        {
            Debug.LogError("[ClickManager] PathFinderController is missing; local click path prediction is disabled.");
        }

        CharMoveToLocationDto dto = CharMoveToLocationDto.FromUnity(objectId, destination, from);
        state.ChangeIntention(Intention.INTENTION_MOVE_TO, dto);
    }
}
