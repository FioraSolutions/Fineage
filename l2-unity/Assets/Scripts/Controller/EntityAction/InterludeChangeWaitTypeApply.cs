using UnityEngine;

/// <summary>
/// <c>ChangeWaitType</c> position settle (Mobius carries the settled L2 position). The posture itself is applied by
/// the one <see cref="EntityActionMachine.ChangeWaitType"/> path for hero and remotes alike.
/// </summary>
public static class InterludeChangeWaitTypeApply
{
    public static void SettlePosition(Entity entity, ChangeWaitTypeDto dto)
    {
        if (entity == null || dto == null || entity.Identity == null)
            return;

        if (entity is PlayerEntity || entity is UserEntity)
        {
            SettleUserPawn(entity, dto);
            return;
        }

        L2PawnRange.TrySnapUserToPacket(entity, dto.Position, "ChangeWaitType");
    }

    /// <summary>
    /// User pawns share <see cref="EntitySpawnShared.PlaceUserPawn"/> with spawn. Sit/stand must not change elevation:
    /// the wire position can carry a sit collision offset on Z, so the walk-mesh pick uses the current rooted height.
    /// </summary>
    static void SettleUserPawn(Entity entity, ChangeWaitTypeDto dto)
    {
        Vector3 packet = dto.Position;
        entity.Identity.SetServerPosition(packet);

        Vector3 beforeRoot = entity.transform.position;
        Vector3 reference = ResolveUserPlacementReference(entity, dto.WaitType, packet, beforeRoot);
        bool grounded = EntitySpawnShared.PlaceUserPawn(
            entity.gameObject,
            entity.Identity,
            entity.RaceId,
            reference,
            entity.transform.rotation);

        if (!grounded)
        {
            Debug.LogError(
                PawnPlacement.DescribeMissingGround(entity.Identity.Id, entity.Identity.Name, reference)
                + " context=ChangeWaitType waitType=" + dto.WaitType);
            return;
        }

        if (IsSitStand(dto.WaitType))
            LogSitStandHeight(entity, dto, packet, beforeRoot, reference);
    }

    /// <summary>Exposed for EditMode tests (Editor assembly cannot see <c>internal</c>).</summary>
    public static Vector3 ResolveUserPlacementReference(
        Entity entity,
        WaitType waitType,
        Vector3 packetUnityPos,
        Vector3 currentRootUnityPos)
    {
        if (!IsSitStand(waitType))
            return packetUnityPos;

        // Interlude: posture toggle keeps XZ from the wire but does not jump to the server's sit Z.
        return new Vector3(packetUnityPos.x, currentRootUnityPos.y, packetUnityPos.z);
    }

    static bool IsSitStand(WaitType waitType) =>
        waitType == WaitType.WT_SITTING || waitType == WaitType.WT_STANDING;

    static void LogSitStandHeight(
        Entity entity,
        ChangeWaitTypeDto dto,
        Vector3 packet,
        Vector3 beforeRoot,
        Vector3 reference)
    {
        float placedY = entity.transform.position.y;
        float serverDelta = packet.y - beforeRoot.y;
        float placedDelta = placedY - beforeRoot.y;
        if (Mathf.Abs(serverDelta) < 0.05f && Mathf.Abs(placedDelta) < 0.05f)
            return;

        Debug.Log(
            "[ChangeWaitType] posture settle objectId=" + entity.Identity.Id
            + " race=" + entity.RaceId
            + " waitType=" + dto.WaitType
            + " serverY=" + packet.y.ToString("F3")
            + " groundRefY=" + reference.y.ToString("F3")
            + " rootBeforeY=" + beforeRoot.y.ToString("F3")
            + " rootAfterY=" + placedY.ToString("F3")
            + " serverDeltaM=" + serverDelta.ToString("F3")
            + " placedDeltaM=" + placedDelta.ToString("F3"));
    }
}