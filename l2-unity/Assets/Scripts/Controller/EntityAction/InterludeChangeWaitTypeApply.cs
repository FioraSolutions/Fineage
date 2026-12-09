using UnityEngine;

/// <summary>
/// <c>ChangeWaitType</c> position settle (Mobius carries the settled L2 position). The posture itself is applied by
/// the one <see cref="EntityActionMachine.ChangeWaitType"/> path for hero and remotes alike.
/// </summary>
public static class InterludeChangeWaitTypeApply
{
    public static void SettlePosition(Entity entity, ChangeWaitTypeDto dto)
    {
        if (entity.Identity == null)
            return;

        entity.Identity.SetServerPosition(dto.Position);
        Vector3 stop = GroundSnapHelper.SnapToGroundOrKeep(dto.Position);
        if (entity is PlayerEntity)
        {
            entity.Identity.Position = stop;
            EntitySpawnShared.ApplyGroundedTransform(entity.gameObject, stop, entity.transform.rotation);
            return;
        }

        L2PawnRange.TrySnapUserToPacket(entity, dto.Position, "ChangeWaitType");
    }
}