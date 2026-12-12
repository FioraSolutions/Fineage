using NUnit.Framework;

/// <summary>
/// Skill-flow step 4b (#2167): one SpAtk speed formula from the server's cast time (Mobius skillTime,
/// Creature.java:1809-1832, sent :1943), shared by the speed the animator plays and the wall time the FX follow.
/// </summary>
public sealed class SpAtkSpeedMathEditModeTests
{
    const float Eps = 1e-4f;

    [Test]
    public void Hit_seconds_is_server_time_minus_compensation_never_below_the_minimum()
    {
        Assert.AreEqual(0.92f, SpAtkSpeedMath.HitSeconds(1000), Eps);
        Assert.AreEqual(PlayerStateSpAtk.MinServerHitSeconds, SpAtkSpeedMath.HitSeconds(150), Eps,
            "0.15 s - 0.08 s compensation = 0.07 s is below the 0.1 s minimum");
    }

    [Test]
    public void Hit_window_speed_puts_the_hit_centre_on_the_server_hit_time()
    {
        Assert.AreEqual(0.3f / 0.92f, SpAtkSpeedMath.HitWindowSpeed(0.3f, 1000), Eps);
        Assert.AreEqual(0.3f / 0.1f, SpAtkSpeedMath.HitWindowSpeed(0.3f, 150), Eps, "clamped, not 0.3 / 0.07");
    }

    [Test]
    public void Gesture_fits_the_clip_into_the_server_cast()
    {
        Assert.IsTrue(SpAtkSpeedMath.TryGestureSeconds(1000, out float seconds));
        Assert.AreEqual(0.92f, seconds, Eps);
        Assert.AreEqual(0.95f * 1.5f / 0.92f, SpAtkSpeedMath.GestureSpeed(1.5f, seconds), Eps);

        Assert.IsFalse(SpAtkSpeedMath.TryGestureSeconds(150, out _), "a cast too short for a gesture is reported, not clamped");
        Assert.IsFalse(SpAtkSpeedMath.TryGestureSeconds(0, out _));
    }

    [Test]
    public void Wall_time_is_the_clip_to_switch_to_idle_at_the_linear_speed()
    {
        float speed = SpAtkSpeedMath.HitWindowSpeed(0.3f, 1000);
        Assert.AreEqual(0.95f * 2f / speed, SpAtkSpeedMath.WallSeconds(2f, speed), Eps);
        Assert.AreEqual(0.95f * 2f / 0.01f, SpAtkSpeedMath.WallSeconds(2f, 0f), 1e-2f, "speed floor 0.01");
    }
}
