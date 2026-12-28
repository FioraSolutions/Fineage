using VContainer;
using UnityEngine;

/// <summary>
/// Party apply set (invitation, join result, roster), constructed by the container instead
/// of reached through static facades (#142 slice 3). <see cref="PartyInvitationWindow"/>
/// arrives through <see cref="ILateBound{T}"/> (#142 slice 4).
/// </summary>
public sealed class PartyApplyService
{
    private readonly ILateBound<PartyInvitationWindow> _partyInvite;

    [Inject]
    public PartyApplyService(ILateBound<PartyInvitationWindow> partyInvite)
    {
        _partyInvite = partyInvite;
    }

    public void ApplyAskJoinParty(AskJoinPartyDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            PartyInvitationWindow invite = _partyInvite != null ? _partyInvite.Value : null;
            if (invite == null)
                invite = PartyPacketServices.PartyInvite;
            if (invite == null)
            {
                L2GameUI.EnsurePartyInvitationWindow();
                invite = PartyPacketServices.PartyInvite;
            }

            if (invite == null)
            {
                // No bound window means the invitation cannot be drawn while the zone waits for the answer.
                throw new InterludeDataMissingException(
                    "window", PartyInvitationWindow.LayoutName, "PartyApplyService",
                    "AskJoinParty requestor='" + (packet != null ? packet.RequestorName : "?")
                    + "' objectId=" + (packet != null ? packet.RequestorObjectId : 0)
                    + " cannot be shown: PartyInvitationWindow is not bound.");
            }

            L2GameUI.AttachPartyInvitationWindow(invite);
            invite.AddData(packet);
            invite.ShowWindow();
        });

    public void ApplyPartyJoinResult(int response) => PartyIncomingApply.ApplyJoinResult(response);

    public void ApplyPartyMemberList(NetPartyMemberList list) => PartyIncomingApply.ApplyMemberList(list);
}