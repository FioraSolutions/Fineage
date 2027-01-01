using System;

using UnityEngine;

public partial class PlayerController
{
    public void RestartMoveElseMoveToPawnTrue(ref bool _isMove)
    {
        if (_movementTarget == null)
            return;

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
            return;

        if (PawnIntention.IsMoveToPawn & _isMove == false)
        {
            Vector3 self = VectorUtils.To2D(transform.position);
            Vector3 targetPosition = VectorUtils.To2D(_movementTarget.GetTarget());
            float stop = _movementTarget.GetDistance();
            if (_movementTarget.IsPawnChaseTarget()
                && _movementTarget.NeedsApproach(self, targetPosition))
            {
                // Debug.Log("IsMoveToPawn запуск повтора т.е IsMoveToPawn " + PlayerStatePacketServices.PlayerState.IsMoveToPawn + " state " + PlayerStatePacketServices.PlayerState.State + " Distance " + distance);
                _isMove = true;
            }
        }
    }

    private void SwitchWalkToRun()
    {
        if (_switchWalkToRun)
            return;
        if (L2PlayerMoveGait.IsWalkStart(_moveTimer, RunMode(), false))
            return;

        _switchWalkToRun = true;
        PawnIntention.ChangeState(PlayerState.RUNNING);
        Entity local = DomainPacketServices.LocalPlayer;
        local?.RefreshLocomotionAnimRates();
        PlayerStateMachine machine = PlayerStatePacketServices.PlayerState;
        if (machine != null)
            PlayerLocomotionMoveRefresh.RefreshLocalMoveAnimation(machine);
    }

    private bool RunMode()
    {
        if (DomainPacketServices.LocalPlayer != null)
            return DomainPacketServices.LocalPlayer.Running;
        return _movementTarget != null && _movementTarget.IsRunningServer();
    }

    /// <summary>
    /// Already past the walk wind-up and the new order is the same run (chase
    /// repath), not a fresh click from a stand.
    /// </summary>
    public bool KeepsRunGait()
    {
        return RunMode()
            && _moveTimer > L2PlayerMoveGait.WalkSeconds
            && _moveStoppedAt >= 0f
            && Time.time - _moveStoppedAt <= 0.35f;
    }

    private float GetMovementSpeed()
    {
        bool walking = L2PlayerMoveGait.IsWalkStart(_moveTimer, RunMode(), false);
        return _calcSpeed.GetSpeed(!walking);
    }

    private Vector3 GetNewPosition(Vector3 targetPosition, Vector3 characterPosition , float currentSpeed)
    {

        Vector3 relativeDirection = targetPosition - characterPosition;
        return relativeDirection.normalized * currentSpeed;
    }
}
