using VContainer;
using System.Collections.Generic;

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
            TradeWindow trade = Trade;
            if (trade == null)
            {
                UnityEngine.Debug.LogError("[Trade] TradeStart dropped: TradeWindow is not bound.");
                return;
            }

            trade.ShowWindow(packet != null ? packet.PartnerName : "");
        });

    /// <summary>The zone answered our <c>RequestTrade</c>; a refusal is a message, not a window.</summary>
    public void ApplyRequestResult(int response)
    {
        if (response == 1)
            return;

        UnityEngine.Debug.Log("[Trade] the request was refused by the zone (response=" + response + ").");
    }

    public void ApplyPressOwnOk(bool confirmed) =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.SetOwnConfirmState(confirmed));

    public void ApplyPressOtherOk(bool confirmed) =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.SetPartnerConfirmState(confirmed));

    public void ApplyOwnAdd(ItemInstance item) =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.ApplyOwnOfferItem(item));

    public void ApplyOtherAdd(ItemInstance item) =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.ApplyPartnerOfferItem(item));

    public void ApplyOwnRemove(int objectId) =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.RemoveOfferItem(objectId));

    /// <summary><c>TradeWnd.uc HandleTradeDone</c>: the plate closes.</summary>
    public void ApplyDone() =>
        QueueApplyIncomingPacketServices.Queue(
            () => Trade?.ApplyTradeDone());
}
