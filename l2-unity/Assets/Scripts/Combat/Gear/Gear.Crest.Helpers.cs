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

    public void RefreshPledgeShieldCrestBindings()
    {
        if (_leftHandShield == null || _leftHandShield.Id != PledgeShieldCrestBinder.ClanHallPledgeShieldItemId)
            return;
        int crestId = ResolveOwnerClanCrestId();
        UnityEngine.Transform bone = GetShieldBone();
        if (bone == null || string.IsNullOrEmpty(shieldName))
            return;
        for (int i = 0; i < bone.childCount; i++)
        {
            UnityEngine.Transform child = bone.GetChild(i);
            if (child != null && child.name.StartsWith(shieldName, System.StringComparison.Ordinal))
                PledgeShieldCrestBinder.Bind(child.gameObject, PledgeShieldCrestBinder.ClanHallPledgeShieldItemId, crestId);
        }
    }
}