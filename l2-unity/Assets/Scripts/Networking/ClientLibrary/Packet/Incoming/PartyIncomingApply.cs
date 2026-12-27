/// <summary>
/// Single apply path for party roster and inviter join-result (#2977). HUD + client-owned sysmsg 305 only.
/// </summary>
public static class PartyIncomingApply
{
    public static void ApplyMemberList(NetPartyMemberList list) =>
        QueueApplyIncomingPacketServices.Queue(() => PartyPacketServices.ApplyMemberList(list));

    public static void ApplyJoinResult(int response) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            if (response != 0)
                return;
            NetChatFeed.NoteSystem(InterludeSystemMsgFormat.Format(PartySystemMsgIds.DeclinedToJoinParty, ""));
        });
}