using UnityEngine.UIElements;

public partial class EnchantWindow
{
    public override void HideWindow()
    {
        if (_isWindowHidden)
            return;

        bool cancel = _zoneWire && !_closingFromServer;
        StopEnchantAnim();
        _zoneWire = false;
        _pendingZoneResult = default;
        _scrollItem = null;
        _selectItem = null;
        _session.Close();
        ClearGrid();
        UpdateControlsInteractivity(true);
        ItemEnchantPacketServices.ReleaseInventoryReveal();
        base.HideWindow();

        if (!cancel)
            return;

        IZoneTransport game = ZoneCommands.Transport;
        if (game != null)
            ZoneCommands.Send(new RequestEnchantItemCommand(-1));
    }

    private void WireFrameClose()
    {
        if (_frameCloseWired || _windowEle == null)
            return;
        VisualElement frameClose = GetElementByClass("btn-close-frame")
            ?? _windowEle.Q(InterludeWindowTitleChrome.CloseButtonName);
        if (frameClose == null)
            return;
        frameClose.RegisterCallback<MouseUpEvent>(evt => OnCancelClicked());
        _frameCloseWired = true;
    }

    private void SetWindowTitle(string title)
    {
        if (_windowEle == null)
            return;
        Label label = _windowEle.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (label != null)
            label.text = title ?? "";
    }

    private void RequestEnchantItem(int objectId)
    {
        ZoneCommands.Send(new RequestEnchantItemCommand(objectId));
    }
}
