using UnityEngine;

/// <summary>
/// Local hero chase for server <c>MoveToPawn</c>. Mobius defers a new move while
/// <c>isAttackingNow</c>; the client mirrors that for swings so a repath mid-clip does not
/// clear <see cref="PlayerEntity.IsAttack"/> and restart the run gait every tick on a fleeing mob.
/// </summary>
public static class LocalMoveToPawnChase
{
    public static void ApplyFromPacket(PlayerController controller, ModelMovePawn model)
    {
        if (controller == null || model == null || model.TarEntity() == null)
            return;

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        PlayerStateMachine sm = PlayerStatePacketServices.PlayerState;
        if (sm != null && ShouldDeferForSwing(sm))
        {
            sm.QueueMoveToPawn(model);
            return;
        }

        if (TryRetargetActiveChase(controller, model, sm))
            return;

        controller.ThinkMoveToPawn(model);
    }

    public static bool ShouldDeferForSwing(PlayerStateMachine sm)
    {
        if (sm == null)
            return false;
        if (PlayerSwingSequence.IsSwinging)
            return true;
        return sm.State == PlayerState.ATTACKING && sm.Intention == Intention.INTENTION_ATTACK;
    }

    static bool TryRetargetActiveChase(PlayerController controller, ModelMovePawn model, PlayerStateMachine sm)
    {
        if (sm == null || !sm.IsMoveToPawn || sm.Intention != Intention.INTENTION_MOVE_TO_PAWN)
            return false;
        if (!controller.TryGetChaseActor(out Entity current))
            return false;

        Entity target = model.TarEntity();
        if (current != target)
            return false;

        float stop = model.Distance();
        Vector3 pawnPos = target.transform.position;
        Vector3 self = controller.transform.position;

        L2PawnRange.IgnorePawnCollision(DomainPacketServices.LocalPlayer, target);

        if (ChaseStopRing.NeedsApproach(self, pawnPos, stop))
        {
            if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
                return true;

            bool running = DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.Running;
            controller.MoveToPoint(new MovementTarget(target.transform, stop, running));
            sm.IsMoveToPawn = true;
            if (sm.State == PlayerState.WALKING || sm.State == PlayerState.RUNNING)
                sm.NotifyEvent(Event.MOVE_TO);
        }
        else if (controller.RunningToDestination)
        {
            controller.StopMove();
            L2PawnRange.ClearIgnoredPawn(DomainPacketServices.LocalPlayer);
        }

        return true;
    }
}