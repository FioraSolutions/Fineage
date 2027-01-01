using System;
using UnityEngine;
using System.Collections.Generic;

public partial class PlayerStateMachine : MonoBehaviour
{
    public void NotifyEvent(Event evt , object payload = null)
    {
        //if (_enableLogs) Debug.Log("[StateMachine][EVENT] " + evt);
        _stateInstance?.HandleEvent(evt , payload);
    }

    public bool ShouldKeepLocomotion()
    {
        if (_currentState == PlayerState.WALKING || _currentState == PlayerState.RUNNING)
            return true;
        if (_currentIntention == Intention.INTENTION_MOVE_TO ||
            _currentIntention == Intention.INTENTION_MOVE_TO_PAWN)
            return true;
        PlayerController found = ControllerPacketServices.Player;
        IPlayerPawn pawn = found;
        return found != null && pawn.RunningToDestination;
    }

    public void OnWaitReturn()
    {
        // WaitReturnLog.Dump("PlayerStateMachine.OnWaitReturn");
        NotifyEvent(Event.WAIT_RETURN);
    }

    /// <summary>
    /// Mobius <c>ActionFailed</c>: drop a pending click-move intention without forcing IDLE locomotion state,
    /// cast swing, or gait (the zone carries those on other opcodes when it wants them).
    /// </summary>
    public void ReleaseActionFailedUnlock()
    {
        if (_currentIntention != Intention.INTENTION_MOVE_TO &&
            _currentIntention != Intention.INTENTION_MOVE_TO_PAWN)
            return;

        _intentionInstance?.Exit();
        _currentIntention = Intention.INTENTION_IDLE;
        InitializeIntention();
        IsMoveToPawn = false;
    }

    public void ToggleRide()
    {
        if (Player == null || _currentState == PlayerState.DEAD)
            return;
        StriderRideService ride = AnimationPacketServices.StriderRide;
        if (ride == null)
            return;

        if (ride.IsRiding(Player))
            ride.Dismount(Player);
        else if (!ride.TryMount(Player))
            return;

        NotifyEvent(Event.RIDE);
    }
}
