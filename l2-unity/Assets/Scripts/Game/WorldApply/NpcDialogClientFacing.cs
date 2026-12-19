using UnityEngine;

/// <summary>
/// NPC dialog facing is a single server-authored heading (StopRotation / PositionCorrection). The client must not keep
/// rotating the merchant toward the local player via <see cref="PawnFacingTracker.BeginFollow"/>, locomotion
/// <c>LookAlong</c>, or a stale <see cref="L2PawnYawDrive"/> after talk starts or ends (#2109, #2550).
/// </summary>
public static class NpcDialogClientFacing
{
    public static void OnDialogOpened(int npcObjectId)
    {
        if (npcObjectId <= 0)
            return;
        ClearClientPawnGlue(npcObjectId, "npc-dialog-open");
    }

    public static void OnDialogClosed(int npcObjectId)
    {
        if (npcObjectId <= 0)
            return;
        ClearClientPawnGlue(npcObjectId, "npc-dialog-close");
    }

    static void ClearClientPawnGlue(int npcObjectId, string reason)
    {
        CombatPacketServices.Facing?.EndFollow(npcObjectId, reason);

        World world = WorldApplyIncomingPacketServices.GameWorld;
        if (world == null)
            return;

        Entity npc = world.GetEntityNoLockSync(npcObjectId);
        if (npc == null)
            return;

        EntityActionVisual.CancelMove(npc);
        L2PawnYawDrive drive = npc.GetComponent<L2PawnYawDrive>();
        if (drive != null)
            drive.Stop();

        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null)
            return;

        if (npc.ActionSlot != null && npc.ActionSlot.Target == local)
        {
            npc.ActionSlot.Target = null;
            npc.ActionSlot.PawnDist = 0f;
        }

        if (npc.AttackTarget == local.transform)
            npc.AttackTarget = null;
    }
}