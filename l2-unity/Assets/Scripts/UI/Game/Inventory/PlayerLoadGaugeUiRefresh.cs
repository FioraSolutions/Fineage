/// <summary>
/// Refreshes open inventory / character status weight gauges when Stats load changes
/// (StatusUpdate CUR_LOAD / MAX_LOAD), without waiting for an ItemList repaint.
/// </summary>
public static class PlayerLoadGaugeUiRefresh
{
    public static void RefreshIfLocalPlayer(Entity entity)
    {
        if (entity == null || DomainPacketServices.LocalPlayer != entity)
            return;

        if (entity.Stats is not PlayerStats stats)
        {
            UnityEngine.Debug.LogError(
                "[LoadGauge] local player stats are missing; weight gauges were not refreshed.");
            return;
        }

        InventoryWindow inventory = InventoryPacketServices.Window;
        if (inventory != null)
            inventory.UpdateStats(stats);

        CharacterInfoWindow characterInfo = HudCorePacketServices.CharacterInfo;
        if (characterInfo != null)
            characterInfo.RefreshWeightGauge(stats);
    }
}