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
        EntityIdentity identity = entity.Identity;
        Vector3 packet = dto.Position;
        Vector3 rootBefore = entity.transform.position;
        Vector3 replicatedBefore = identity.Position;
        Vector3 serverBefore = identity.ServerPosition;
        Quaternion rotation = entity.transform.rotation;

        Vector3 reference = ResolveUserPlacementReference(entity, dto.WaitType, packet, rootBefore);
        bool grounded = EntitySpawnShared.PlaceUserPawn(
            entity.gameObject,
            identity,
            entity.RaceId,
            reference,
            rotation);

        if (!grounded)
        {
            WorldPlacement.ApplyPose(entity.gameObject, replicatedBefore, rotation);
            identity.Position = replicatedBefore;
            if (identity.ServerPosition != serverBefore)
                identity.SetServerPosition(serverBefore);
            Debug.LogError(
                PawnPlacement.DescribeMissingGround(identity.Id, identity.Name, reference)
                + " context=ChangeWaitType waitType=" + dto.WaitType);
            return;
        }

        identity.SetServerPosition(ReplicateGroundedServerPosition(packet, entity.transform.position, dto.WaitType));

        if (IsSitStand(dto.WaitType))
            LogSitStandHeight(entity, dto, packet, rootBefore, reference);
    }

    /// <summary>
    /// Mobius sit/stand packets carry collision-adjusted Z; the replicated server root must match the grounded
    /// pawn so await/resnap paths that read <see cref="EntityIdentity.ServerPosition"/> do not pop the hero
    /// on the first move after standing.
    /// </summary>
    public static Vector3 ReplicateGroundedServerPosition(
        Vector3 packetUnityPos,
        Vector3 groundedRootUnityPos,
        WaitType waitType)
    {
        if (!IsSitStand(waitType))
            return packetUnityPos;

        return new Vector3(packetUnityPos.x, groundedRootUnityPos.y, packetUnityPos.z);
    }

    /// <summary>
    /// Placement reference for <see cref="EntitySpawnShared.PlaceUserPawn"/>. Exposed for EditMode tests (Editor
    /// assembly cannot see <c>internal</c>).
    /// </summary>
    /// <remarks>
    /// Sit/stand (Interlude): posture is in-place on the current floor deck. The wire position can include sit collision
    /// and capsule offsets (Mobius Z → Unity Y; other components must not move the rooted pawn). Grounding therefore
    /// re-resolves at the current root X/Y/Z via <see cref="EntitySpawnShared.PlaceUserPawn"/>, not at the wire vector.
    /// Other wait types (e.g. fake death) use the full wire Unity position.
    /// </remarks>
    public static Vector3 ResolveUserPlacementReference(
        Entity entity,
        WaitType waitType,
        Vector3 packetUnityPos,
        Vector3 currentRootUnityPos)
    {
        if (!IsSitStand(waitType))
            return packetUnityPos;

        return currentRootUnityPos;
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