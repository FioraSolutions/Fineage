using System;

using UnityEngine;

public partial class PlayerController
{
    public void RestartMoveElseMoveToPawnTrue(ref bool _isMove)
    {
        if (_movementTarget == null)
            return;

        if (PawnIntention.IsMoveToPawn & _isMove == false)
        {
            Vector3 self = VectorUtils.To2D(transform.position);
            Vector3 targetPosition = VectorUtils.To2D(_movementTarget.GetTarget());
            float stop = _movementTarget.GetDistance();
            if (ChaseStopRing.NeedsApproach(self, targetPosition, stop))
            {
                // Debug.Log("IsMoveToPawn запуск повтора т.е IsMoveToPawn " + PlayerStatePacketServices.PlayerState.IsMoveToPawn + " state " + PlayerStatePacketServices.PlayerState.State + " Distance " + distance);
                _isMove = true;
            }
        }
    }

    private void SetPositionServer(MovementTarget _movementTarget , Vector3 targetPosition)
    {
        if (_movementTarget.GetDistance() == 0.1f)
        {
            var _targetPosition = new Vector3(targetPosition.x, transform.position.y, targetPosition.z);
            transform.position = _targetPosition;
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
        PawnIntention.NotifyEvent(Event.MOVE_TO);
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
