using UnityEngine;

public sealed partial class EntityActionAttack
{
    public static void ClearDeferredRemoteMelee(Entity entity)
    {
        if (entity?.ActionSlot == null)
            return;
        entity.ActionSlot.DeferredRemoteMeleeAttack = null;
    }

    internal static bool TryFlushDeferredRemoteMelee(Entity entity)
    {
        if (entity == null || entity.IsDead() || entity.ActionSlot == null)
            return false;

        AttackDto pending = entity.ActionSlot.DeferredRemoteMeleeAttack;
        if (pending == null)
            return false;

        Entity target = ControllerPacketServices.GameWorld != null
            ? ControllerPacketServices.GameWorld.GetEntityNoLockSync(pending.TargetId)
            : null;
        if (target == null || target == entity || target.IsDead())
        {
            ClearDeferredRemoteMelee(entity);
            return false;
        }

        if (ShouldPreserveChaseLocomotion(entity, pending.AttackerPos))
            return false;

        entity.ActionSlot.DeferredRemoteMeleeAttack = null;
        EntityActionVisual.CancelMove(entity);
        L2PawnRange.TrySnapUserToPacket(entity, pending.AttackerPos, "Attack pos");
        CombatPacketServices.EnsureFacing().TurnOnce(entity.Identity.Id, entity.transform, target.transform);
        entity.ActionSlot.AttackSwingId++;
        EntityActionVisual.PlayMeleeAttack(entity);
        CombatPacketServices.Hits?.ArmRemoteMeleeHit(entity, target, pending);
        return true;
    }

    static void StoreDeferredRemoteMelee(Entity entity, AttackDto attack)
    {
        if (entity?.ActionSlot == null || attack == null)
            return;
        entity.ActionSlot.DeferredRemoteMeleeAttack = attack;
    }
}