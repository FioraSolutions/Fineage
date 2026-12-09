using System;
using VContainer;

/// <summary>
/// Trade apply facade (#142 batch slice 150; locator queue slice 255). Re-homes from <see cref="TradeStartIncomingPacketServices"/>.
///
/// Trade wire packet handler entry (#142 batch slice 142).
/// </summary>
public static class TradeStartApplyIncomingPacketServices
{
    public static void Queue(Action action) => QueueApplyIncomingPacketServices.Queue(action);

    public static void ApplyTradeStart(TradeStartDto packet) =>
        Queue(() =>
        {
            if (packet == null)
            {
                throw new InterludeDataMissingException(
                    "packet", "TradeStart", "TradeStartApplyIncomingPacketServices",
                    "The zone sent TradeStart with no body, so the exchange cannot be opened.");
            }

            TradeApplyService service = ResolveTradeApply();
            service.ApplyStart(packet);
        });

    /// <summary>
    /// The apply facade from the game container.
    /// </summary>
    /// <exception cref="InterludeDataMissingException">
    /// There is no game container, or the container cannot resolve <see cref="TradeApplyService"/>. Both mean
    /// the DI registration is broken; returning null turned that into "TradeStart was dropped" with no
    /// exchange and no visible cause.
    /// </exception>
    static TradeApplyService ResolveTradeApply()
    {
        if (App.GameContainer == null)
        {
            throw new InterludeDataMissingException(
                "service", nameof(TradeApplyService), "App.GameContainer",
                "There is no game container, so TradeStart cannot be applied.");
        }

        try
        {
            return App.GameContainer.Resolve<TradeApplyService>();
        }
        catch (Exception ex)
        {
            // A broken registration must surface as itself, not as a dropped packet.
            throw new InterludeDataMissingException(
                "service", nameof(TradeApplyService), "App.GameContainer",
                "Resolving the trade apply facade failed: " + ex.Message);
        }
    }
}
