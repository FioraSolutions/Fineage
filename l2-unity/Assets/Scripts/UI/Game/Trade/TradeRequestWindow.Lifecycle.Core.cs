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
        RegisterTradeRequestLocaleHook();
    }

    /// <summary>
    /// TradeWnd.uc <c>HandleReceiveStartTrade</c>: <c>ParseInt(param, "targetID")</c>, then
    /// <c>DialogShow(7, MakeFullSystemMsg(GetSystemMessage(100), Info.Name, ""))</c>. The dialog is the only
    /// thing this window draws — the old Gracia plate and gauge are gone.
    /// <para>
    /// The name comes from the packet: the retail <c>TradeAsk</c> carries the requestor's name, and the world
    /// may not have spawned the player yet when the question arrives.
    /// </para>
    /// </summary>
    public void AddData(SendTradeRequestDto request)
    {
        if (request == null)
        {
            throw new InterludeDataMissingException(
                "packet", "TradeAsk", "TradeRequestApplyService",
                "The trade request arrived with no body, so there is no requestor to name or answer.");
        }

        _senderId = request.SenderId;
        _requesterName = request.SenderName;
        if (string.IsNullOrEmpty(_requesterName))
        {
            // TradeWnd.uc names the requestor with Info.Name from the world; the packet carries the same
            // name. An empty one paints "$c1 is requesting a trade" with the name blank.
            throw new InterludeDataMissingException(
                "player name", "objectId " + _senderId, "TradeAsk.RequestorName",
                "The question would read ' is requesting a trade' with no partner.");
        }
    }

    /// <summary>
    /// The request has no body of its own: it raises the shared DialogBox in style 7. <c>Player.ShowDialogWindow</c>
    /// equivalent — a second request while the modal is busy is dropped by the dialog itself.
    /// </summary>
    public void ShowWindow()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        // The id travels in the callback, not in a field: a request from B that arrives while A's question is
        // still up must not retarget A's OK at B. The gate keeps A's callbacks, so they keep A's id.
        int senderId = _senderId;
        string requesterName = _requesterName;
        bool shown = dialog.ShowConfirm(
            DialogBoxIds.TradeRequest,
            InterludeSystemMsgFormat.Format(SysMsgTradeRequest, requesterName),
            TimeoutSeconds,
            (id, answer) => OnDialogAnswered(senderId),
            id => OnDialogDeclined(senderId));
        if (!shown)
        {
            // TradeWnd.uc HandleReceiveStartTrade only calls DialogShow; a modal already in use refuses the
            // question and the retail client answers nothing, so the offer simply expires on the asker's side.
            // Refusing here is parity, not a dropped request: the gate keeps the visible question intact.
            Debug.LogWarning(
                "[TradeRequest] request from objectId " + senderId
                + " not shown: DialogBox is in use.");
        }
    }

    /// <summary><c>TradeWnd.uc HandleDialogOK</c> → <c>AnswerTradeRequest(true)</c>.</summary>
    private void OnDialogAnswered(int senderId)
    {
        ZoneCommands.Send(new AnswerTradeRequestCommand(1, senderId));
    }

    /// <summary>
    /// <c>TradeWnd.uc HandleDialogCancel</c> and <c>OnProgressTimeUp</c> → <c>AnswerTradeRequest(false)</c>.
    /// </summary>
    private void OnDialogDeclined(int senderId)
    {
        ZoneCommands.Send(new AnswerTradeRequestCommand(0, senderId));
    }

    /// <summary>A hidden request window is only a handle for the dialog; nothing is painted on it.</summary>
}
