/// <summary>Repaint HUD surfaces when a deferred crest texture arrives from <see cref="NetOpcode.CrestData"/>.</summary>
public static class CrestUiRefresh
{
    static bool _wired;

    public static void EnsureWired()
    {
        if (_wired)
            return;
        _wired = true;
        L2InterludeCrestRegistry.CrestStored += OnCrestStored;
    }

    static void OnCrestStored(int kind, int crestId)
    {
        if (crestId <= 0)
            return;

        HudCorePacketServices.Target?.RefreshPledgeCrestPresentation();
        HudCorePacketServices.CharacterInfo?.RefreshClanTab();
        ClanPacketServices.Clan?.RefreshMasterClanCrest();
        if (kind == L2InterludeCrestKind.Pledge)
        {
            PledgeShieldCrestBinding.RefreshAll();
            PlayerEntity local = DomainPacketServices.LocalPlayer;
            Gear gear = local != null ? local.GetComponent<Gear>() : null;
            gear?.RefreshPledgeShieldCrestBindings();
        }
    }
}