using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow
{
    public override void HideWindow()
    {
        if (_isWindowHidden)
            return;

        StopEnchantAnim();
        bool shouldSendCancel = _state.Close(_closingFromServer);
        _pendingZoneResult = default;
        _scrollItem = null;
        ClearGrid();
        ItemEnchantPacketServices.ReleaseInventoryReveal();
        base.HideWindow();

        if (!shouldSendCancel)
            return;

        IZoneTransport game = ZoneCommands.Transport;
        if (game != null)
            ZoneCommands.Send(new RequestEnchantItemCommand(-1));
    }

    private void WireFrameClose()
    {
        if (_frameCloseWired || _windowEle == null)
            return;

        VisualElement frameClose = _windowEle.Q<VisualElement>(InterludeWindowTitleChrome.CloseButtonName)
            ?? GetElementByClass("btn-close-frame");
        if (frameClose == null)
        {
            Debug.LogError("[ItemEnchantWnd] Missing title-bar close button.");
            return;
        }

        frameClose.RegisterCallback<MouseUpEvent>(evt => OnCancelClicked());
        _frameCloseWired = true;
    }

    private void SetWindowTitle(string title)
    {
        if (_windowEle == null)
            return;

        Label label = _windowEle.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (label != null)
            label.text = title;
    }

    private void RequestEnchantItem(int objectId)
    {
        ZoneCommands.Send(new RequestEnchantItemCommand(objectId));
    }
}
