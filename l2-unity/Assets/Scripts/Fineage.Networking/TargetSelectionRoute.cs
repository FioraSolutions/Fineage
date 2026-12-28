using Fineage.Net.Contract;

/// <summary>
/// Receiver of a routed target-selection packet: the local player's own target window, or the aim of another pawn.
/// </summary>
public interface ITargetSelectionSink
{
    /// <summary>Own selection (Mobius <c>MyTargetSelected</c>): target window + nameplate colour.</summary>
    void OwnSelected(MyTargetSelectDto dto);
    /// <summary>Own selection dropped by the zone (Mobius <c>TargetUnselected</c> to self).</summary>
    void OwnCleared(int clearedTargetObjectId);
    /// <summary>Another player aimed at <paramref name="targetObjectId"/> (Mobius <c>TargetSelected</c>).</summary>
    void PeerSelected(int selectorObjectId, int targetObjectId);
    /// <summary>Another player dropped their aim (Mobius <c>TargetUnselected</c> broadcast).</summary>
    void PeerCleared(int selectorObjectId);
}

/// <summary>
/// One route for the zone's TargetSelected / TargetUnselected opcodes (#2191). Net carries both Mobius packets on
/// one opcode: <see cref="TargetSelectedNetMsg.SelectorObjectId"/> 0 is the receiver's own selection
/// (Mobius Player.java:4789 <c>sendPacket(new MyTargetSelected(this, target))</c>), anything else is a peer's aim
/// (Player.java:4800-4801 "To others the new target, and not yourself!" <c>broadcastToVisiblePlayers(TargetSelected)</c>).
/// Applying a peer's selection to the own target is what made a party share one target.
/// </summary>
public static class TargetSelectionRoute
{
    public static void Selected(TargetSelectedNetMsg msg, ITargetSelectionSink sink)
    {
        if (msg.SelectorObjectId == 0)
            sink.OwnSelected(MyTargetSelectDto.FromNet(msg.TargetObjectId, msg.ColorHint));
        else
            sink.PeerSelected(msg.SelectorObjectId, msg.TargetObjectId);
    }

    public static void Unselected(TargetUnselectedNetMsg msg, ITargetSelectionSink sink)
    {
        if (msg.SelectorObjectId == 0)
            sink.OwnCleared(msg.TargetObjectId);
        else
            sink.PeerCleared(msg.SelectorObjectId);
    }
}
