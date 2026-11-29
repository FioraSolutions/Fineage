using System;
using NUnit.Framework;

public sealed class AnimNotifyChanceEditModeTests
{
    static Func<int, int, int> Roll(int value) => (min, maxExclusive) =>
    {
        Assert.AreEqual(1, min);
        Assert.AreEqual(101, maxExclusive);
        return value;
    };

    static Func<int, int, int> NeverRolled => (min, max) => throw new AssertionException("must not roll");

    [Test]
    public void Random_30_plays_on_rolls_1_to_30_and_not_on_31_to_100()
    {
        Assert.IsTrue(AnimNotifyChance.ShouldFire(30, Roll(1)));
        Assert.IsTrue(AnimNotifyChance.ShouldFire(30, Roll(30)));
        Assert.IsFalse(AnimNotifyChance.ShouldFire(30, Roll(31)));
        Assert.IsFalse(AnimNotifyChance.ShouldFire(30, Roll(100)));
    }

    [Test]
    public void Random_0_never_plays()
    {
        for (int roll = 1; roll <= 100; roll++)
            Assert.IsFalse(AnimNotifyChance.ShouldFire(0, Roll(roll)), "roll=" + roll);
    }

    [Test]
    public void Random_100_and_authored_overshoot_always_play_without_rolling()
    {
        Assert.IsTrue(AnimNotifyChance.ShouldFire(100, NeverRolled));
        Assert.IsTrue(AnimNotifyChance.ShouldFire(250, NeverRolled));
    }

    [Test]
    public void Class_without_random_always_plays_without_rolling()
    {
        Assert.IsTrue(AnimNotifyChance.ShouldFire(AnimNotifyBinding.NoRandom, NeverRolled));
    }

    [Test]
    public void Negative_random_other_than_the_sentinel_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimNotifyChance.ShouldFire(-7, Roll(1)));
    }

    [Test]
    public void Missing_roll_source_throws()
    {
        Assert.Throws<ArgumentNullException>(() => AnimNotifyChance.ShouldFire(30, null));
    }

    [Test]
    public void Over_a_full_roll_range_random_30_plays_exactly_30_of_100()
    {
        int plays = 0;
        for (int roll = 1; roll <= 100; roll++)
            if (AnimNotifyChance.ShouldFire(30, Roll(roll)))
                plays++;
        Assert.AreEqual(30, plays);
    }
}
