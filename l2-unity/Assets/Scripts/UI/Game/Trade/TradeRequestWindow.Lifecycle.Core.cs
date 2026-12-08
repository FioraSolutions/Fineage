using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class TradeRequestWindow : L2PopupWindow
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WireTradePacketServices();
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void WireTradePacketServices()
    {
        TradePacketServices.Bind(tradeRequest: this);
    }

    /// <summary>
    /// TradeWnd.uc <c>HandleReceiveStartTrade</c>: <c>ParseInt(param, "targetID")</c>, then
    /// <c>DialogShow(7, MakeFullSystemMsg(GetSystemMessage(100), Info.Name, ""))</c>. The dialog is the only
    /// thing this window draws — the old Gracia plate and gauge are gone.
    /// </summary>
    public void AddData(SendTradeRequestDto request)
    {
        _senderId = request != null ? request.SenderId : 0;
        _requesterName = ResolveRequesterName(_senderId);
    }

    private string ResolveRequesterName(int objectId)
    {
        World world = Worlds;
        string name = world != null ? world.GetEntityName(objectId) : "";
        if (string.IsNullOrEmpty(name))
        {
            Debug.LogError(
                "[Trade] requestor objectId " + objectId + " is not in the world — the question would "
                + "show an empty name.");
            return "";
        }

        return name;
    }

    /// <summary>
    /// The request has no body of its own: it raises the shared DialogBox in style 7. <c>Player.ShowDialogWindow</c>
    /// equivalent — a second request while the modal is busy is dropped by the dialog itself.
    /// </summary>
    public void ShowWindow()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        if (dialog == null)
        {
            Debug.LogError(
                "[Trade] DialogBox is unavailable — the trade request from objectId " + _senderId
                + " cannot be shown; the zone will time it out.");
            return;
        }

        _dialogOpen = true;
        dialog.ShowConfirm(
            DialogId,
            DialogBoxWindow.FormatSystemMessage(SysMsgTradeRequest, _requesterName),
            TimeoutSeconds,
            OnDialogAnswered,
            OnDialogDeclined);
    }

    /// <summary><c>TradeWnd.uc HandleDialogOK</c> → <c>AnswerTradeRequest(true)</c>.</summary>
    private void OnDialogAnswered(int id, string answer)
    {
        _dialogOpen = false;
        ZoneCommands.Send(new AnswerTradeRequestCommand(1, _senderId));
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleDialogCancel</c> and <c>OnProgressTimeUp</c> → <c>AnswerTradeRequest(false)</c>.
    /// </summary>
    private void OnDialogDeclined(int id)
    {
        _dialogOpen = false;
        ZoneCommands.Send(new AnswerTradeRequestCommand(0, _senderId));
    }

    /// <summary>A hidden request window is only a handle for the dialog; nothing is painted on it.</summary>
    public override void HideWindow()
    {
        _dialogOpen = false;
        base.HideWindow();
    }
}
