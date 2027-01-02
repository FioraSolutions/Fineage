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
        RegisterPartyInvitationLocaleHook();
    }

    /// <summary>
    /// <c>AskJoinParty</c>: the inviter's name and object id. The distribution type is not part of the
    /// Interlude question (sysstring 66), so it is not painted.
    /// </summary>
    public void AddData(AskJoinPartyDto request)
    {
        if (request == null)
        {
            throw new InterludeDataMissingException(
                "packet", "AskJoinParty", "PartyApplyService",
                "The invitation arrived with no body, so there is no inviter to name or answer.");
        }

        _requestorObjectId = request.RequestorObjectId;
        if (string.IsNullOrEmpty(request.RequestorName))
        {
            // Interlude names the inviter from the packet: an empty one paints "$c1 is inviting you" blank.
            throw new InterludeDataMissingException(
                "player name", "objectId " + _requestorObjectId, "AskJoinParty.RequestorName",
                "The invitation would read ' is inviting you to join a party' with no inviter.");
        }

        _inviterName = request.RequestorName;
    }

    /// <summary>
    /// Shows the invitation on the shared DialogBox. The old Gracia <c>JoinPartyWindow</c> plate and its
    /// earth gauge are gone: one modal draws both the trade request and the party invitation.
    /// </summary>
    public void ShowWindow()
    {
        DialogBoxWindow dialog = DialogBoxPacketServices.Ensure();
        // Same reason as the trade ask: the answer must carry the id of the question it belongs to, not the id
        // of the newest packet that happened to arrive while the modal was busy.
        int requestorObjectId = _requestorObjectId;
        bool shown = dialog.ShowConfirm(
            DialogBoxIds.PartyInvitation,
            InterludeSystemMsgFormat.Format(SysMsgPartyInvitation, _inviterName),
            TimeoutSeconds,
            (id, answer) => OnDialogAnswered(requestorObjectId),
            id => OnDialogDeclined(requestorObjectId));
        if (!shown)
        {
            // The party invitation is raised the same way as the trade ask; a busy modal refuses it and the
            // original client answers nothing, letting the inviter's request expire. Not a data error.
            Debug.LogWarning(
                "[PartyInvitation] invitation from objectId " + requestorObjectId
                + " not shown: DialogBox is in use.");
        }
    }

    private void OnDialogAnswered(int requestorObjectId)
    {
        SendAnswer(1, requestorObjectId);
    }

    private void OnDialogDeclined(int requestorObjectId)
    {
        SendAnswer(0, requestorObjectId);
    }

    private void SendAnswer(int response, int requestorObjectId)
    {
        ZoneCommands.Send(new RequestAnswerJoinPartyCommand(response, requestorObjectId));
    }
}
