public partial class Gear
{
    int ResolveOwnerClanCrestId()
    {
        if (_ownerId <= 0)
            return 0;
        World world = WorldApplyPacketServices.GameWorld;
        if (world == null)
            return 0;
        Entity entity = world.GetEntityNoLockSync(_ownerId);
        return entity != null && entity.Identity != null ? entity.Identity.ClanCrestId : 0;
    }
}