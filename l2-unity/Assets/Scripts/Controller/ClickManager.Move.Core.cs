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

        if (MoveTrace2972.Enabled)
            MoveTrace2972.BeginClick();

        _lastClickPosition = hit.point;

        StopFollow();
        // Mobius PlayerAI.setIntentionMoveTo while isAttackingNow(): the server saves the move and replays it at the
        // swing end, so the click is sent but the pawn must not run (and cut the swing animation) in the meantime.
        // The server's MoveState at the swing end starts the run.
        if (PlayerSwingSequence.IsSwinging)
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("move.deferred", "reason=swing dest=" + _lastClickPosition);
            if (MoveTrace2972.Enabled)
                MoveTrace2972Snapshot.Record("click.deferred", "reason=swing");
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
        if (MoveTrace2972.Enabled)
        {
            Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(lastClickPosition);
            Vector3 fromL2 = VectorUtils.ConvertPosUnityToL2j(from);
            MoveTrace2972Snapshot.Record(
                "move.packet_sent",
                "from=" + Mathf.RoundToInt(fromL2.x) + "," + Mathf.RoundToInt(fromL2.y) + "," + Mathf.RoundToInt(fromL2.z)
                + " dest=" + Mathf.RoundToInt(l2.x) + "," + Mathf.RoundToInt(l2.y) + "," + Mathf.RoundToInt(l2.z));
        }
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
        CharMoveToLocationDto dto = CharMoveToLocationDto.FromUnity(objectId, destination, from);
        if (MoveTrace2972.Enabled)
        {
            float dist = VectorUtils.Distance2D(from, destination);
            MoveTrace2972Snapshot.Record(
                "click.predict",
                "dist2d=" + dist.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }
        state.ChangeIntention(Intention.INTENTION_MOVE_TO, dto);
    }
}
