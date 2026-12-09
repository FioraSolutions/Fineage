using System;
using VContainer;

/// <summary>
/// Trade window apply set (start / confirm / offer / done), constructed by the container
/// instead of reached through static facades (#142 slice 3). <see cref="TradeWindow"/>
/// arrives through <see cref="ILateBound{T}"/> (#142 slice 4).
/// </summary>
public sealed class TradeApplyService
{
    private readonly ILateBound<TradeWindow> _trade;

    [Inject]
    public TradeApplyService(ILateBound<TradeWindow> trade)
    {
        _trade = trade;
    }

    public TradeWindow Trade => _trade != null ? _trade.Value : null;

    /// <summary><c>TradeWnd.uc HandleStartTrade</c> via TradeStart.</summary>
    public void ApplyStart(TradeStartDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            if (packet == null)
            {
                throw new InterludeDataMissingException(
                    "packet", "TradeStart", "TradeStartApplyIncomingPacketServices",
                    "The zone sent TradeStart with no body, so the exchange cannot be opened.");
            }

            TradeWindow trade = RequireTrade("TradeStart");
            if (string.IsNullOrEmpty(packet.PartnerName))
            {
                // TradeWnd.uc HandleStartTrade writes Info.Name into TargetName; an empty one paints the
                // exchange header blank, so this is missing data, not a default.
                throw new InterludeDataMissingException(
                    "player name", "objectId " + packet.PlayerId, "TradeStart.PartnerName",
                    "The exchange plate would open with no partner name.");
            }
            trade.ShowWindow(packet.PartnerName);
        });

    public void ApplyPressOwnOk(bool confirmed) =>
        QueueApplyIncomingPacketServices.Queue(
            () => RequireTrade("TradeConfirmState (own)").SetOwnConfirmState(confirmed));

    public void ApplyPressOtherOk(bool confirmed) =>
        QueueApplyIncomingPacketServices.Queue(
            () => RequireTrade("TradeConfirmState (partner)").SetPartnerConfirmState(confirmed));

    public void ApplyOwnAdd(ItemInstance item) =>
        QueueApplyIncomingPacketServices.Queue(
            () => RequireTrade("TradeOwnAdd").ApplyOwnOfferItem(item));

    public void ApplyOtherAdd(ItemInstance item) =>
        QueueApplyIncomingPacketServices.Queue(
            () => RequireTrade("TradeOtherAdd").ApplyPartnerOfferItem(item));

    /// <summary><c>TradeWnd.uc HandleTradeDone</c>: the plate closes.</summary>
    public void ApplyDone() =>
        QueueApplyIncomingPacketServices.Queue(
            () => RequireTrade("TradeFinished").ApplyTradeDone());

    /// <summary>
    /// The window the packet needs. A packet that arrives with no bound window means the HUD did not build
    /// TradeWnd; swallowing it left the exchange half-applied (a confirm the player never sees, an offer
    /// that vanishes) with only a log line behind it.
    /// </summary>
    private TradeWindow RequireTrade(string packetName)
    {
        TradeWindow trade = Trade;
        if (trade == null)
        {
            throw new InterludeDataMissingException(
                "window", TradeWindow.LayoutName, "TradeApplyService",
                packetName + " cannot be applied: TradeWindow is not bound to the game container.");
        }

        return trade;
    }
}
