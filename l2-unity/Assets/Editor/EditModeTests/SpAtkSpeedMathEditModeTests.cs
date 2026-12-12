using NUnit.Framework;

/// <summary>
/// Skill-flow step 4b (#2167): one SpAtk speed formula from the server's cast time (Mobius skillTime,
/// Creature.java:1809-1832, sent :1943), shared by the speed the animator plays and the wall time the FX follow.
/// Expected numbers are derived from the constants of <see cref="SpAtkSpeedMath"/>, the single source.
/// </summary>
public sealed class SpAtkSpeedMathEditModeTests
{
    const float Eps = 1e-4f;
    const float Comp = SpAtkSpeedMath.HitTimeCompensationSeconds;
    const float Min = SpAtkSpeedMath.MinServerHitSeconds;
    const float Switch = SpAtkSpeedMath.SwitchToIdleNormalizedTime;

    [Test]
    public void Hit_seconds_is_server_time_minus_compensation_never_below_the_minimum()
    {
        Assert.AreEqual(1f - Comp, SpAtkSpeedMath.HitSeconds(1000), Eps);
        int tooShortMs = (int)((Min + Comp) * 1000f) - 30;
        Assert.AreEqual(Min, SpAtkSpeedMath.HitSeconds(tooShortMs), Eps, "below the minimum after compensation → the minimum");
    }

    [Test]
    public void Hit_window_centre_lands_on_the_compensated_server_hit_time()
    {
        Assert.AreEqual(0.3f / (1f - Comp), SpAtkSpeedMath.HitWindowSpeed(0.3f, 1000), Eps);
        int tooShortMs = (int)((Min + Comp) * 1000f) - 30;
        Assert.AreEqual(0.3f / Min, SpAtkSpeedMath.HitWindowSpeed(0.3f, tooShortMs), Eps, "clamped hit time");
    }

    [Test]
    public void Gesture_fits_the_clip_into_the_server_cast_in_one_checked_call()
    {
        Assert.IsTrue(SpAtkSpeedMath.TryGesture(1000, 1.5f, out float seconds, out float speed));
        Assert.AreEqual(1f - Comp, seconds, Eps);
        Assert.AreEqual(Switch * 1.5f / (1f - Comp), speed, Eps);

        int tooShortMs = (int)((Min + Comp) * 1000f) - 30;
        Assert.IsFalse(SpAtkSpeedMath.TryGesture(tooShortMs, 1.5f, out _, out float noSpeed), "too short for a gesture: refused, not clamped");
        Assert.AreEqual(0f, noSpeed);
        Assert.IsFalse(SpAtkSpeedMath.TryGesture(0, 1.5f, out _, out _));
        Assert.IsFalse(SpAtkSpeedMath.TryGesture(1000, 0f, out _, out _), "a clip without length cannot be fitted");
        Assert.IsFalse(SpAtkSpeedMath.TryGesture(1000, float.NaN, out _, out _));
    }

    [Test]
    public void Wall_time_is_the_clip_to_switch_to_idle_at_the_linear_speed()
    {
        float speed = SpAtkSpeedMath.HitWindowSpeed(0.3f, 1000);
        Assert.IsTrue(SpAtkSpeedMath.TryWallSeconds(2f, speed, out float wall));
        Assert.AreEqual(Switch * 2f / speed, wall, Eps);
    }

    [Test]
    public void Wall_time_of_a_non_positive_speed_or_clip_is_refused_not_floored()
    {
        Assert.IsFalse(SpAtkSpeedMath.TryWallSeconds(2f, 0f, out float wall));
        Assert.AreEqual(0f, wall);
        Assert.IsFalse(SpAtkSpeedMath.TryWallSeconds(2f, -1f, out _));
        Assert.IsFalse(SpAtkSpeedMath.TryWallSeconds(2f, float.NaN, out _));
        Assert.IsFalse(SpAtkSpeedMath.TryWallSeconds(2f, float.PositiveInfinity, out _));
        Assert.IsFalse(SpAtkSpeedMath.TryWallSeconds(0f, 1f, out _));
    }
}
