public partial class EnchantWindow
{
    private void ApplySuccessFeedback(ItemInstance itemInstance)
    {
        int level = _pendingZoneResult.EnchantLevel;
        if (level <= 0 && itemInstance != null)
            level = itemInstance.EnchantLevel;

        if (_textLabel != null)
            _textLabel.text = InterludeItemEnchantWnd.FormatResultText(isSuccess: true, enchantLevel: level, crystalCount: 0);
    }

    private void ApplyFailureFeedback(ItemInstance itemInstance)
    {
        if (_textLabel != null)
            _textLabel.text = InterludeItemEnchantWnd.FormatResultText(
                isSuccess: false,
                enchantLevel: 0,
                crystalCount: _pendingZoneResult.CrystalCount);

        SetIconGradeCrystal(itemInstance);
    }
}
