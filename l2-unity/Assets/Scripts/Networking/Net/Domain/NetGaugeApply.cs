using Fineage.Net.Contract;
using UnityEngine;

/// <summary>Owner-only SetupGauge → cast bar / breath bar (Mobius Creature.java).</summary>
public static class NetGaugeApply
{
    public static void ApplySetupGauge(SetupGaugeNetMsg msg)
    {
        if (msg == null)
            return;

        switch (msg.Color)
        {
            case SetupGaugeColor.Blue:
                ApplyCastGauge(msg);
                break;
            case SetupGaugeColor.Cyan:
                BreathGaugeOverlay.ApplyServerGauge(msg.CurrentMs, msg.MaxMs);
                break;
            case SetupGaugeColor.Red:
            case SetupGaugeColor.Green:
                Debug.LogError(
                    "[SetupGauge] color " + msg.Color + " is not wired on the client yet "
                    + "(currentMs=" + msg.CurrentMs + " maxMs=" + msg.MaxMs + ").");
                break;
            default:
                Debug.LogError(
                    "[SetupGauge] unknown color id " + msg.Color
                    + " (currentMs=" + msg.CurrentMs + " maxMs=" + msg.MaxMs + ").");
                break;
        }
    }

    static void ApplyCastGauge(SetupGaugeNetMsg msg)
    {
        if (msg.CurrentMs <= 0)
        {
            CastBarOverlay.Cancel();
            return;
        }

        CastBarOverlay.Begin(msg.CurrentMs);
    }
}