using System;

using UnityEngine;

public partial class PlayerController : MonoBehaviour
{
    public void Update()
    {
        StepLocalMove(Time.deltaTime);
    }

    void StepLocalMove(float deltaTime)
    {
        if (_controller == null || !_controller.enabled)
            return;

        if (LocalMovementReconcile.IsLocalPlayerMovementBlocked())
        {
            if (_isMove)
                StopMove();
            return;
        }

        //Если мы не двигаемся но мы в состоянии MoveToPawnDto == true тогда мы следим за обьектом двинется он или нет если двинется мы подбегаем к нему
        //Если мы получим MoveToPawnDto == false мы останавливаем слежение
        RestartMoveElseMoveToPawnTrue(ref _isMove);

        if (!_isMove)
            return;

        bool wyvernFly = PlayerWyvernFlightMovement.IsLocalWyvernFlightActive();
        Vector3 characterPosition = wyvernFly ? transform.position : VectorUtils.To2D(transform.position);
        Vector3 targetPosition = wyvernFly
            ? _movementTarget.GetTarget()
            : VectorUtils.To2D(_movementTarget.GetTarget());

        bool needsApproach = wyvernFly
            ? _movementTarget.NeedsApproachFly(characterPosition, targetPosition)
            : _movementTarget.NeedsApproach(characterPosition, targetPosition);

        if (needsApproach)
        {
            _moveTimer += deltaTime;
            SwitchWalkToRun();

            float speed = GetMovementSpeed();
            Vector3 velocity = GetNewPosition(targetPosition, characterPosition, speed);

            // APawn::calcVelocity arrival clamp (Pawn.h): when the remaining
            // distance is below this frame's step, Velocity = Dest / DeltaTime so
            // the pawn lands on the destination instead of overshooting and
            // snapping back on the next frame.
            Vector3 toTarget = targetPosition - characterPosition;
            float toTargetDist = toTarget.magnitude;
            float stepLength = speed * deltaTime;
            if (toTargetDist > 0.0001f && toTargetDist < stepLength)
                velocity = toTarget / deltaTime;

            if (wyvernFly)
            {
                velocity = PlayerWyvernFlightMovement.BlendVerticalApproach(
                    velocity, characterPosition, targetPosition, speed, deltaTime);
            }
            else
            {
                velocity.y = ApplyGravity(deltaTime);
            }

            // Interlude LineagePawn (APawn): physWalking + calcVelocity set planar
            // velocity toward the destination each tick; physicsRotation (with
            // bRotateToDesired) turns yaw toward DesiredRotation at RotationRate.Yaw
            // (0xFDE8). Velocity and facing are updated independently — same pairing
            // as MovementData.StepCharInfo for CharInfo pawns.
            StepLocalPawnYaw(targetPosition, deltaTime);

            _controller.Move(velocity * deltaTime);

            PlayerEntity local = DomainPacketServices.LocalPlayer;
            if (!wyvernFly && _controller.isGrounded && local != null)
                PawnGroundingAuthority.NoteWalkRootIfOnSolidGround(local, transform.position);

            _isFirst = false;
            if (_pp_sender != null)
                _pp_sender.TickWhileMoving(transform.position, PlayerPositionSender.ToL2Heading(transform.eulerAngles.y), deltaTime);
        }
        else
        {
            if (LocalPathWaypointQueue.TryAdvanceAfterArrival(out MovementTarget nextSegment))
            {
                MoveToPoint(nextSegment);
                return;
            }

            NotifyEvent(PawnIntention.State);
            StopMove();
        }
    }

    private void NotifyEvent(PlayerState state)
    {
        if (state == PlayerState.RUNNING | state == PlayerState.WALKING)
            PawnIntention.NotifyEvent(Event.ARRIVED);
    }
}
