using NUnit.Framework;
using UnityEngine;

public sealed class ChaseStopRingEditModeTests
{
    const float Stop = 2f;
    static readonly Vector3 Pawn = Vector3.zero;

    [Test]
    public void Within_stop_ring_uses_slack_so_borderline_range_counts_as_in_range()
    {
        Vector3 self = new Vector3(Stop + ChaseStopRing.ArrivalSlackMeters * 0.5f, 0f, 0f);
        Assert.IsTrue(ChaseStopRing.IsWithin(self, Pawn, Stop));
        Assert.IsFalse(ChaseStopRing.NeedsApproach(self, Pawn, Stop));
    }

    [Test]
    public void Needs_approach_only_beyond_slack_past_stop_distance()
    {
        Vector3 barelyIn = new Vector3(Stop + ChaseStopRing.ArrivalSlackMeters, 0f, 0f);
        Assert.IsTrue(ChaseStopRing.IsWithin(barelyIn, Pawn, Stop));
        Assert.IsFalse(ChaseStopRing.NeedsApproach(barelyIn, Pawn, Stop));

        Vector3 stepOut = new Vector3(Stop + ChaseStopRing.ArrivalSlackMeters + 0.01f, 0f, 0f);
        Assert.IsFalse(ChaseStopRing.IsWithin(stepOut, Pawn, Stop));
        Assert.IsTrue(ChaseStopRing.NeedsApproach(stepOut, Pawn, Stop));
    }

    [Test]
    public void Hysteresis_prevents_stop_restart_oscillation_on_fleeing_mob()
    {
        Vector3 atStop = new Vector3(Stop, 0f, 0f);
        Assert.IsTrue(ChaseStopRing.IsWithin(atStop, Pawn, Stop), "arrive at nominal stop");
        Assert.IsFalse(ChaseStopRing.NeedsApproach(atStop, Pawn, Stop), "do not immediately resume chase");

        Vector3 microFlee = new Vector3(Stop + 0.05f, 0f, 0f);
        Assert.IsTrue(ChaseStopRing.IsWithin(microFlee, Pawn, Stop), "still inside slack after tiny flee");
        Assert.IsFalse(ChaseStopRing.NeedsApproach(microFlee, Pawn, Stop));
    }
}