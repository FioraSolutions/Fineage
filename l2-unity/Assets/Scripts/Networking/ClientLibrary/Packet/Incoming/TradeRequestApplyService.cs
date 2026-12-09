using VContainer;

/// <summary>
/// Trade request window apply, constructed by the container instead of reached through the
/// static facade (#142 slice 3). <see cref="TradeRequestWindow"/> arrives through
/// <see cref="ILateBound{T}"/> (#142 slice 4).
/// </summary>
public sealed class TradeRequestApplyService
{
    private readonly ILateBound<TradeRequestWindow> _tradeRequest;

    [Inject]
    public TradeRequestApplyService(ILateBound<TradeRequestWindow> tradeRequest)
    {
        _tradeRequest = tradeRequest;
    }

    public void ApplySendTradeRequest(SendTradeRequestDto packet) =>
        QueueApplyIncomingPacketServices.Queue(() =>
        {
            TradeRequestWindow window = _tradeRequest != null ? _tradeRequest.Value : null;
            if (window == null)
            {
                // No bound window means the HUD did not build TradeRequestWindow: the question would be
                // lost while the zone waits for an answer that never comes.
                throw new InterludeDataMissingException(
                    "window", TradeRequestWindow.LayoutName, "TradeRequestApplyService",
                    "TradeAsk cannot be shown: TradeRequestWindow is not bound to the game container.");
            }

            window.AddData(packet);
            window.ShowWindow();
        });
}
