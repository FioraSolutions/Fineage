using NUnit.Framework;
using UnityEngine;

/// The char-select pawn walks through the world's rate rule (PlayerLocomotionPlayback / LocomotionGait.PlaybackRateForSequence):
/// every race x sex x weapon walk clip has a clip, an original sequence clock and a baked stride, so a lobby pawn never
/// falls back to a hand-tuned walk_speed / ground speed.
public sealed class LobbyNativeWalkEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        LocomotionStrideCatalog.ClearForTests();
    }

    [Test]
    public void Every_race_sex_resolves_a_planted_feet_walk_for_hand_and_1HS()
    {
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
        {
            foreach (string clip in new[] { "walk_hand", "walk_1HS" })
            {
                var subject = PlayerLocomotionPlayback.Subject.FromProfile(row.Profile);
                bool ok = PlayerLocomotionPlayback.TryNativeGroundSpeed(subject, null, true, clip, out float ground);
                float rate = ok ? PlayerLocomotionPlayback.ResolveWalkRate(subject, null, clip, ground, ground) : 0f;
                string who = PlayerLocomotionPlayback.DescribeProfile(row.Profile) + " clip=" + clip;
                Assert.IsTrue(ok, who + ": lobby walk did not resolve");
                Assert.Greater(ground, 0.3f, who + " ground m/s");
                Assert.Less(ground, 6f, who + " ground m/s");
                Assert.GreaterOrEqual(rate, LocomotionGait.MinWalkRate, who + " rate");
                Assert.LessOrEqual(rate, LocomotionGait.MaxRate, who + " rate");
            }
        }
    }

    [Test]
    public void Native_walk_rate_is_the_world_rate_at_authored_speed()
    {
        // current == authored: rate is the import scale, whatever the ground speed is.
        float rate = LocomotionGait.PlaybackRateForSequence(1.7f, 1.7f, 0.5f, 0.8f, LocomotionGait.MinWalkRate, LocomotionGait.MaxRate);
        Assert.AreEqual(0.625f, rate, 1e-4f);
    }
}
