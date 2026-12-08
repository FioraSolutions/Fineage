using System;
using System.Collections.Generic;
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
                LogMissing("TradeStart", "the packet body");
                return;
            }

            TradeApplyService service = ResolveTradeApply();
            if (service == null)
            {
                LogMissing("TradeStart", "TradeApplyService");
                return;
            }

            service.ApplyStart(packet);
        });

    static TradeApplyService ResolveTradeApply()
    {
        if (App.GameContainer == null)
            return null;
        try
        {
            return App.GameContainer.Resolve<TradeApplyService>();
        }
        catch
        {
            return null;
        }
    }

    static void LogMissing(string packetName, string dependency) =>
        UnityEngine.Debug.LogError(
            "[Trade] " + packetName + " was dropped: " + dependency + " is not bound.");
}
