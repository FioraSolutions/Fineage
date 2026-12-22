public partial class EnchantWindow
{
    public void ShowWindow(ItemInstance scroll)
    {
        StopEnchantAnim();
        base.ShowWindow();

        _scrollItem = scroll;
        string scrollName = scroll != null ? scroll.GetName() : "";
        int scrollObjectId = scroll != null ? scroll.ObjectId : 0;
        _session.Open(scrollObjectId, scrollName);

        string sysTitle = TablePacketServices.SysStrings != null
            ? TablePacketServices.SysStrings.GetInterlude(ItemEnchantSessionState.SysStringTitle)
            : null;
        SetWindowTitle(ItemEnchantSessionState.FormatWindowTitle(sysTitle, scrollName));

        PopulateEligibleItems(scroll);
        SetStatusText(GetChooseTargetPrompt());
        UpdateControlsInteractivity(true);
    }

    public void HandleEnchantResult(EnchantResult result)
    {
        switch (result)
        {
            case EnchantResult.Success:
                EnchantInventoryRevealPolicy.BeginRoll();
                _session.ApplyOutcome(ItemEnchantOutcome.Success, true);
                StartEnchantAnim(true);
                break;
            case EnchantResult.Cancelled:
                _session.ApplyOutcome(ItemEnchantOutcome.Close, true);
                ItemEnchantPacketServices.ReleaseInventoryReveal();
                HideWindow();
                break;
            case EnchantResult.UnSuccess:
            case EnchantResult.Unk_Result_1:
            case EnchantResult.Unk_Result_4:
                EnchantInventoryRevealPolicy.BeginRoll();
                _session.ApplyOutcome(ItemEnchantOutcome.Fail, true);
                StartEnchantAnim(false);
                break;
        }
    }
}
