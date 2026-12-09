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

    public void ApplyPartyJoinResult(int response)
    {
        string text = response == 1
            ? "Your party invitation was accepted."
            : "Your party invitation was declined.";
        UnityEngine.Debug.Log("[Party] " + text);
        ChatTypeData data = ChatTypes.GetById(0);
        if (data == null)
            return;
        CreatureMessage message = new CreatureMessage("Party", text, data);
        ChatApplyIncomingPacketServices.ApplyMessage(apply => apply.CreatureSay(message));
    }

    public void ApplyPartyMemberList(NetPartyMemberList list) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            PartyPacketServices.ApplyMemberList(list);
            string summary = FormatPartyMemberList(list);
            UnityEngine.Debug.Log("[Party] " + summary);
            ChatTypeData data = ChatTypes.GetById(0);
            if (data != null)
            {
                CreatureMessage message = new CreatureMessage("Party", summary, data);
                ChatApplyIncomingPacketServices.ApplyMessage(apply => apply.CreatureSay(message));
            }
        });

    /// <summary>One-line party roster summary for chat feedback. Display only — no wire codec.</summary>
    internal static string FormatPartyMemberList(in NetPartyMemberList list)
    {
        if (list.Members == null || list.Members.Length == 0)
            return "Party: (none)";
        var names = new string[list.Members.Length];
        for (int i = 0; i < list.Members.Length; i++)
            names[i] = list.Members[i].Name ?? "?";
        return "Party (" + list.Members.Length + "): " + string.Join(", ", names);
    }
}
