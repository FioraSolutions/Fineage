using UnityEngine;

public partial class EnchantWindow
{
    public void BeginZoneSelect(ItemInstance scroll)
    {
        if (scroll == null)
        {
            Debug.LogError("[ItemEnchantWnd] BeginZoneSelect called with null scroll.");
            return;
        }
        if (!_layoutReady)
        {
            Debug.LogError("[ItemEnchantWnd] BeginZoneSelect called before Interlude layout initialized.");
            return;
        }

        StopEnchantAnim();
        _scrollItem = scroll;
        _pendingZoneResult = default;
        _state.Open(scroll.ObjectId, zoneWire: true);

        base.ShowWindow();
        PopulateEnchantableItems(scroll);

        string baseTitle = ResolveSysString(
            InterludeItemEnchantWnd.SysStringWindowTitle,
            InterludeItemEnchantWnd.DefaultWindowTitle);
        SetWindowTitle(InterludeItemEnchantWnd.FormatWindowTitle(baseTitle, scroll.GetName()));

        if (_textLabel != null)
            _textLabel.text = ResolvePromptText();

        if (AudioPacketServices.Audio != null)
            AudioPacketServices.Audio.PlayUISound("window_open");
    }

    public void ApplyZoneResult(NetEnchantResult result)
    {
        _pendingZoneResult = result;
        NetEnchant.ResultAnim anim = NetEnchant.AnimOf(result.Result);
        if (anim == NetEnchant.ResultAnim.Close || anim == NetEnchant.ResultAnim.None)
        {
            ItemEnchantPacketServices.ReleaseInventoryReveal();
            CloseFromServer();
            return;
        }

        StartEnchantAnim(anim == NetEnchant.ResultAnim.Success, closeAfterAnim: true);
    }

    public void AbortZone()
    {
        if (!_state.IsZoneWire)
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
