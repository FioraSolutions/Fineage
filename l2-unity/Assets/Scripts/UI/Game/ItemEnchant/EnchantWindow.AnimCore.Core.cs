public partial class EnchantWindow
{
    public void ShowWindow(ItemInstance item)
    {
        if (!_layoutReady)
            return;

        StopEnchantAnim();
        _scrollItem = item;
        _pendingZoneResult = default;
        _state.Open(item != null ? item.ObjectId : 0, zoneWire: false);

        base.ShowWindow();
        PopulateEnchantableItems(item);

        string baseTitle = ResolveSysString(
            InterludeItemEnchantWnd.SysStringWindowTitle,
            InterludeItemEnchantWnd.DefaultWindowTitle);
        string scrollName = item != null ? item.GetName() : null;
        SetWindowTitle(InterludeItemEnchantWnd.FormatWindowTitle(baseTitle, scrollName));

        if (_textLabel != null)
            _textLabel.text = ResolvePromptText();
    }

    public void HandleEnchantResult(EnchantResult result)
    {
        switch (result)
        {
            case EnchantResult.Success:
                EnchantInventoryRevealPolicy.BeginRoll();
                StartEnchantAnim(isSuccess: true, closeAfterAnim: false);
                break;
            case EnchantResult.Cancelled:
                ItemEnchantPacketServices.ReleaseInventoryReveal();
                HideWindow();
                break;
            case EnchantResult.UnSuccess:
            case EnchantResult.Unk_Result_1:
            case EnchantResult.Unk_Result_4:
                EnchantInventoryRevealPolicy.BeginRoll();
                StartEnchantAnim(isSuccess: false, closeAfterAnim: false);
                break;
        }
    }
}
