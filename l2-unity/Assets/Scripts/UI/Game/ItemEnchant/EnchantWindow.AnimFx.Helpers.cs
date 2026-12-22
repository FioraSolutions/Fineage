public partial class EnchantWindow
{
    private void SetResultTextSuccess(ItemInstance itemInstance)
    {
        int level = _pendingZoneResult.EnchantLevel;
        if (level <= 0 && itemInstance != null)
            level = itemInstance.EnchantLevel;
        SetStatusText(ItemEnchantSessionState.FormatSuccessMessage(level));
    }

    private void SetResultTextFail()
    {
        SetStatusText(ItemEnchantSessionState.FormatFailMessage(_pendingZoneResult.CrystalCount));
    }

    private void PlayEnchantResultSound(bool isSuccess)
    {
        AudioPacketServices.Audio?.PlayUISound(ItemEnchantSessionState.SoundTokenForResult(isSuccess));
    }
}
