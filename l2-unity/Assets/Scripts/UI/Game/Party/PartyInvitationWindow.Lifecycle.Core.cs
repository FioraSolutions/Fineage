using System;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class PartyInvitationWindow : L2PopupWindow
{
    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            WirePartyPacketServices();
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

    private void WirePartyPacketServices()
    {
        PartyPacketServices.Bind(partyInvite: this);
    }

    /// <summary>
    /// <c>AskJoinParty</c>: the inviter's name and object id. The distribution type is not part of the
    /// Interlude question (sysstring 66), so it is not painted.
    /// </summary>
    public void AddData(AskJoinPartyDto request)
    {
        _requestorObjectId = request != null ? request.RequestorObjectId : 0;
        string name = request != null ? request.RequestorName : "";
        if (string.IsNullOrEmpty(name))
        {
            Debug.LogError(
                "[Party] AskJoinParty without a requestor name (objectId " + _requestorObjectId
                + ") — the invitation would be anonymous.");
            name = "";
        }

        _inviterName = name;
    }

    /// <summary>
    /// Shows the invitation on the shared DialogBox. The old Gracia <c>JoinPartyWindow</c> plate and its
    /// earth gauge are gone: one modal draws both the trade request and the party invitation.
    /// </summary>
    public void ShowWindow()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        if (dialog == null)
        {
            Debug.LogError(
                "[Party] DialogBox is unavailable — the invitation from objectId " + _requestorObjectId
                + " cannot be shown; the zone will time it out.");
            return;
        }

        _dialogOpen = true;
        dialog.ShowConfirm(
            DialogBoxIds.PartyInvitation,
            DialogBoxWindow.FormatSystemMessage(SysMsgPartyInvitation, _inviterName),
            TimeoutSeconds,
            OnDialogAnswered,
            OnDialogDeclined);
    }

    private void OnDialogAnswered(int id, string answer)
    {
        _dialogOpen = false;
        SendAnswer(1);
    }

    private void OnDialogDeclined(int id)
    {
        _dialogOpen = false;
        SendAnswer(0);
    }

    private void SendAnswer(int response)
    {
        ZoneCommands.Send(new RequestAnswerJoinPartyCommand(response, _requestorObjectId));
    }

    public override void HideWindow()
    {
        _dialogOpen = false;
        base.HideWindow();
    }
}
