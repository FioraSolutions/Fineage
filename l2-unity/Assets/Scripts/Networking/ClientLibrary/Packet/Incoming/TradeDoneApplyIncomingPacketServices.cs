using System;

/// <summary>
/// Trade apply facade (#142 batch slice 150; locator queue slice 255). Re-homes from <see cref="TradeDoneIncomingPacketServices"/>.
/// 
/// Trade wire packet handler entry (#142 batch slice 142).
/// </summary>
public static class TradeDoneApplyIncomingPacketServices
{
    public static void ApplyTradeDone()
    {
        // Same route as TradeApplyService.ApplyDone: ApplyTradeDone marks the close as ordered by the zone,
        // so the hide does not send RequestTradeDone(false) back. Calling HideWindow directly skipped that.
        TradeWindow trade = LocatorApplyIncomingPacketServices.Trade;
        if (trade == null)
        {
            throw new InterludeDataMissingException(
                "window", TradeWindow.LayoutName, "TradeDoneApplyIncomingPacketServices",
                "TradeFinished cannot be applied: TradeWindow is not bound.");
        }

        trade.ApplyTradeDone();
    }
}
