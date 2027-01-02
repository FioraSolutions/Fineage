using UnityEngine;

public sealed partial class EntityActionMove : IEntityActionProcess
{
    public EntityActionMove(L2PawnRange pawnRange, L2PawnYaw pawnYaw)
    {
        _pawnRange = pawnRange;
        _pawnYaw = pawnYaw;
    }

    public void Enter(Entity entity, object payload)
    {
        if (entity == null || entity.IsDead() || ControllerPacketServices.Moves == null)
            return;
        // A move supersedes any stand-up clip still playing (stale clip-end must not force wait over run).
        EntityActionVisual.ClearSitPose(entity);

        if (payload is CharMoveToLocationDto moveDto)
        {
            bool chaseLeg = VectorUtils.Distance2D(moveDto.OldPosition, moveDto.NewPosition) > 0.12f;
            L2PawnRange.TrySnapUserToPacket(
                entity,
                moveDto.OldPosition,
                "MoveTo origin",
                preserveVisualWhenFar: chaseLeg);
            StartMoveToPoint(entity, moveDto.NewPosition);
            return;
        }

        if (payload is Vector3 point)
        {
            StartMoveToPoint(entity, point);
            return;
        }

        if (payload is MoveToPawnDto pawnDto)
            StartMoveToPawn(entity, pawnDto);
    }
}
