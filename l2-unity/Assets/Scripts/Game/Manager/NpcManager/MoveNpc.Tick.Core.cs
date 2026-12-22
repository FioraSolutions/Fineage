using UnityEngine;

public partial class MoveNpc : MonoBehaviour
{
    private void MoveToPoint(Vector3 target, bool ignoreDist)
    {

        if (target != null)
        {
            var gravityOffTransform = new Vector3(transform.position.x, 0, transform.position.z);
            var gravityOffTarget = new Vector3(target.x, 0, target.z);
            float monsterSpeed = GetMonsterSpeed();
            // пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅ пїЅпїЅпїЅпїЅ
            float distance = Vector2.Distance(gravityOffTarget, gravityOffTransform);


            if (distance >= stoppingDistance | ignoreDist == true)
            {

                Vector3 point = gravityOffTarget - gravityOffTransform;
                Vector3 lookDir = point.normalized;

                // Clamp the final step to land exactly on target (Interlude
                // calcVelocity: Dest/dt when remaining distance < one frame step),
                // so NPCs stop without overshooting / a cut-off jerk.
                float stepLength = monsterSpeed * Time.deltaTime;
                if (stepLength >= distance)
                    monsterSpeed = distance / Time.deltaTime;

                if (_isTeleport == false)
                {
                    _detectedIsMove = true;
                    // Same as Mobius MoveActor on a geo-valid segment: write XY, do not
                    // push the capsule into the wall (that leaves the walk cycle running).
                    if (_controller != null && _controller.enabled)
                        _controller.enabled = false;
                    Vector3 dest = new Vector3(gravityOffTarget.x, transform.position.y, gravityOffTarget.z);
                    if (L2PawnWalk.TryStep(transform.position, dest, monsterSpeed, Time.deltaTime, out Vector3 stepped))
                    {
                        float serverY = _entity?.Identity != null
                            ? _entity.Identity.ServerPosition.y
                            : transform.position.y;
                        transform.position = WorldPlacement.KeepOnBrushForPawn(stepped, serverY);
                    }

                    if (lookDir.sqrMagnitude > 0.0001f)
                    {
                        Quaternion lookRotation = Quaternion.LookRotation(lookDir);
                        transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 5.0f);
                    }
                }

                if (_lastPos == transform.position)
                {
                    OnFinish(target);
                }
            }
            else
            {
                OnFinish(target);
            }

            _lastPos = transform.position;
        }
    }

    private void OnFinish(Vector3 target)
    {
        // Debug.Log("MoveMonster: пїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅ пїЅпїЅпїЅпїЅ!!!! " + this.name);
        _isMove = false;
        _isFollow = false;

        float serverY = _entity?.Identity != null
            ? _entity.Identity.ServerPosition.y
            : transform.position.y;
        Vector3 dest = new Vector3(target.x, serverY, target.z);
        transform.position = WorldPlacement.KeepOnBrushForPawn(dest, serverY);
        _detectedIsMove = false;
        if (EntityActionPacketServices.Actions != null)
            EntityActionPacketServices.Actions.NotifyArrived(_entity);
        SyncMoveNpcRegistration();
    }
}
