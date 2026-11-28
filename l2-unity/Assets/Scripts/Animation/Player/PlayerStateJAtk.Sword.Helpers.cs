using UnityEngine;

public partial class PlayerStateJAtk
{
    private float GetFullAttackCycleMs(int objectId, string animName)
    {
        Entity entity = null;
        World world = WorldApplyPacketServices.GameWorld;
        if (world != null && objectId > 0)
            entity = world.GetEntityNoLockSync(objectId);
        if (entity == null)
            entity = DomainPacketServices.LocalPlayer;

        return AttackTimingHelper.ResolveAttackCycleMs(entity, animName);
    }
}
