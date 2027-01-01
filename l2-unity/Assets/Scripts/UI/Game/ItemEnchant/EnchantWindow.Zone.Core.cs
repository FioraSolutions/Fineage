public partial class EnchantWindow
{
    public void BeginZoneSelect(ItemInstance scroll)
    {
        if (scroll == null)
            return;

        _zoneWire = true;
        _scrollItem = scroll;
        ShowWindow(scroll);
        AudioPacketServices.Audio?.PlayUISound("window_open");
    }

    public void ApplyZoneResult(NetEnchantResult result)
    {
        _pendingZoneResult = result;
        NetEnchant.ResultAnim anim = NetEnchant.AnimOf(result.Result);
        if (anim == NetEnchant.ResultAnim.Close || anim == NetEnchant.ResultAnim.None)
        {
            _session.ApplyOutcome(ItemEnchantOutcome.Close, true);
            ItemEnchantPacketServices.ReleaseInventoryReveal();
            CloseFromServer();
            return;
        }

        ItemEnchantOutcome outcome = anim == NetEnchant.ResultAnim.Success
            ? ItemEnchantOutcome.Success
            : ItemEnchantOutcome.Fail;
        bool closeAfterAnim = NetEnchant.CloseAfterResultAnimation(result.Result);
        _session.ApplyOutcome(outcome, closeAfterAnim);
        StartEnchantAnim(outcome == ItemEnchantOutcome.Success);
    }

    public void AbortZone()
    {
        if (!_zoneWire)
            return;
        CloseFromServer();
    }

    private void CloseFromServer()
    {
        _closingFromServer = true;
        HideWindow();
        _closingFromServer = false;
    }
}
