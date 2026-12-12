using NUnit.Framework;

/// <summary>
/// #2178: golden values of <see cref="CastPhaseTimingMath"/>. Every row was produced by the OLD
/// <c>MagicCastData.Setup</c> (dev 94854a762a, before the math moved into the plan) for the same inputs; the harness that
/// ran both implementations on 200 000 random inputs without a difference is /workspace/fineage-tools/castmath-parity
/// (box). A change of any client cast-timing formula (pad, native/notify conversion, filler, rescale, pin, stretch)
/// moves these numbers and turns this red — change them only when the Interlude client timing itself is re-verified.
/// </summary>
public class CastPhaseTimingGoldenEditModeTests
{
    const float Tol = 1e-4f;

    static void Check(
        float hitMs, float flightMs, float[] clips, float shotEvent, int style, bool mix,
        float mid, float end, float shot, float shotAt, float wallMid, float wallEnd, float wallShot,
        float toShoot, float window)
    {
        CastPhaseTiming t = CastPhaseTimingMath.Compute(hitMs, flightMs, clips, shotEvent, style, mix);
        Assert.AreEqual(mid, t.Speeds.Mid, Tol * System.Math.Max(1f, mid), "speed mid");
        Assert.AreEqual(end, t.Speeds.End, Tol * System.Math.Max(1f, end), "speed end");
        Assert.AreEqual(shot, t.Speeds.Shot, Tol * System.Math.Max(1f, shot), "speed shot");
        Assert.AreEqual(shotAt, t.AnimationShotAtSeconds, Tol, "AttackShot moment");
        Assert.AreEqual(wallMid, t.PhaseWallMidSeconds, Tol, "wall mid");
        Assert.AreEqual(wallEnd, t.PhaseWallEndSeconds, Tol, "wall end");
        Assert.AreEqual(wallShot, t.PhaseWallShotSeconds, Tol, "wall shot");
        Assert.AreEqual(toShoot, t.ServerTimeToShoot, Tol, "server time to shoot");
        Assert.AreEqual(window, t.AdjustedShootWindowSeconds, Tol, "shoot window");
    }

    [Test]
    public void Wind_strike_three_clips_with_flight()
    {
        Check(4000f, 400f, new[] { 2.25f, 0.125f, 1.875f }, 1.2f, 2, false,
            1.1609782f, 0.18364914f, 1.2228261f, 3.6f, 1.9380208f, 2.6186666f, 4.152f, 3.6f, 3.4499998f);
    }

    [Test]
    public void Mix_single_clip_is_pinned_to_the_hit()
    {
        Check(1596f, 0f, new[] { 0.8f }, 0.44f, 10, true,
            0.37484774f, 0.37484774f, 0.37484774f, 1.596f, 0f, 2.1341999f, 2.1341999f, 1.596f, 1.446f);
    }

    [Test]
    public void Mix_three_clips_stretch_the_first()
    {
        Check(1733f, 0f, new[] { 0.7f, 0.65f, 0.8f }, 0.4f, 9, true,
            0.83036774f, 1.1746988f, 1.1881188f, 1.733f, 0.843f, 1.3963332f, 2.0696666f, 1.733f, 1.5830001f);
    }

    [Test]
    public void Two_clip_cast_shares_the_first_speed()
    {
        Check(2200f, 300f, new[] { 0.9f, 1.1f }, 0.5f, 5, false,
            0.6061224f, 0.6061224f, 1.2043796f, 1.9000001f, 0f, 1.4848486f, 2.398182f, 1.9000001f, 1.7500001f);
    }

    [Test]
    public void Short_hit_zeroes_the_filler_and_speeds_the_chain_up()
    {
        Check(500f, 0f, new[] { 0.7f, 0.65f, 0.8f }, 0.4f, 2, false,
            7000f, 3.9795918f, 1.1881188f, 0.5f, 0f, 0.16333333f, 0.8366667f, 0.5f, 0.35f);
    }

    [Test]
    public void Long_hit_with_flight_and_the_long_pad_style()
    {
        Check(6000f, 800f, new[] { 1.1f, 0.4f, 1.3f }, 0.9f, 14, false,
            1.0366153f, 0.11779336f, 1.2111802f, 5.2f, 1.0611459f, 4.456923f, 5.5302563f, 5.2f, 5.0499997f);
    }

    [Test]
    public void No_clips_fall_back_to_the_timeline_scale()
    {
        Check(1500f, 0f, new float[0], 0f, 1, false,
            1f, 1f, 1f, 1.5f, 0f, 1.5f, 1.5f, 1.5f, 1.35f);
    }
}
