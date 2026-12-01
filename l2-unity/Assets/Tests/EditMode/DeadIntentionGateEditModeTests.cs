using System;
using NUnit.Framework;

public sealed class DeadIntentionGateEditModeTests
{
    [Test]
    public void Dead_pawn_refuses_every_intention_except_dead()
    {
        foreach (Intention intention in Enum.GetValues(typeof(Intention)))
        {
            bool allowed = DeadIntentionGate.Allows(PlayerState.DEAD, intention);
            Assert.AreEqual(intention == Intention.INTENTION_DEAD, allowed,
                "state=DEAD intention=" + intention);
        }
    }

    [Test]
    public void Living_pawn_accepts_every_intention()
    {
        foreach (PlayerState state in Enum.GetValues(typeof(PlayerState)))
        {
            if (state == PlayerState.DEAD)
                continue;
            foreach (Intention intention in Enum.GetValues(typeof(Intention)))
                Assert.IsTrue(DeadIntentionGate.Allows(state, intention),
                    "state=" + state + " intention=" + intention);
        }
    }
}
