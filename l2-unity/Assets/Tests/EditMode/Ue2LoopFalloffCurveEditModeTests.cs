using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The looping-actor rolloff curve handed to Unity must follow the UE2 formula
/// <see cref="Ue2SoundAudibility.Attenuation"/> across [r, 100 r]. The old 8 linear segments sat
/// 4.7 dB (3 r) to 7 dB (6 r) too loud (church bell r250, fires r50..120).
/// </summary>
public sealed class Ue2LoopFalloffCurveEditModeTests
{
    const float MaxErrorDb = 0.5f;
    const int Samples = 4000;

    static float Db(float gain) => 20f * Mathf.Log10(gain);

    // Authored radii seen in official-ambient-objects.tsv: footsteps/voices 30, braziers 50, 80, 90, 100, 120, bells 250.
    [TestCase(30f)]
    [TestCase(50f)]
    [TestCase(90f)]
    [TestCase(120f)]
    [TestCase(250f)]
    [TestCase(1000f)]
    public void Curve_stays_within_half_a_db_of_the_ue2_attenuation_over_r_to_100r(float radiusUu)
    {
        AnimationCurve curve = Ue2SoundAudibility.BuildRolloffCurve(radiusUu, out float end);
        float inner = Ue2SoundAudibility.InnerRadiusMeters(radiusUu);
        float outer = Ue2SoundAudibility.OuterRadiusMeters(radiusUu);
        Assert.Greater(end, outer);

        float worstDb = 0f;
        float worstAt = 0f;
        for (int i = 0; i < Samples; i++)
        {
            // Log-spaced samples, 0.1% short of the cutoff where Attenuation itself drops to 0.
            float t = i / (float)(Samples - 1);
            float distance = inner * Mathf.Pow(Ue2SoundAudibility.OuterRadiusScale, t * 0.99999f);
            float expected = Ue2SoundAudibility.Attenuation(distance, radiusUu);
            float actual = curve.Evaluate(distance);
            Assert.Greater(actual, 0f, "curve silent at " + distance + " m (r " + radiusUu + ")");
            float err = Mathf.Abs(Db(actual) - Db(expected));
            if (err > worstDb)
            {
                worstDb = err;
                worstAt = distance / inner;
            }
        }

        Assert.Less(worstDb, MaxErrorDb, "worst error " + worstDb + " dB at " + worstAt + " r (radius " + radiusUu + " uu)");
    }

    [Test]
    public void Curve_matches_ue2_at_the_ratios_where_the_old_curve_overshot()
    {
        const float radiusUu = 250f;
        AnimationCurve curve = Ue2SoundAudibility.BuildRolloffCurve(radiusUu, out _);
        float inner = Ue2SoundAudibility.InnerRadiusMeters(radiusUu);
        foreach (float ratio in new[] { 2f, 3f, 4f, 6f, 10f, 13f, 20f, 40f })
        {
            float d = inner * ratio;
            float expected = 1f / (1f + Ue2SoundAudibility.AlAudioDefaultRolloff * (ratio - 1f));
            Assert.AreEqual(Db(expected), Db(curve.Evaluate(d)), MaxErrorDb, "at " + ratio + " r");
        }
    }

    [Test]
    public void Curve_is_flat_inside_r_and_silent_at_the_cutoff()
    {
        const float radiusUu = 50f;
        AnimationCurve curve = Ue2SoundAudibility.BuildRolloffCurve(radiusUu, out float end);
        float inner = Ue2SoundAudibility.InnerRadiusMeters(radiusUu);
        float outer = Ue2SoundAudibility.OuterRadiusMeters(radiusUu);

        Assert.AreEqual(1f, curve.Evaluate(0f), 0.0001f);
        Assert.AreEqual(1f, curve.Evaluate(inner * 0.5f), 0.0001f);
        Assert.AreEqual(1f, curve.Evaluate(inner), 0.0001f);
        Assert.AreEqual(outer * (1f + Ue2SoundAudibility.RolloffCutoffRampFraction), end, outer * 1e-5f);
        Assert.AreEqual(0f, curve.Evaluate(end), 0.0001f);
        // Past the 100 r cutoff the ramp is already below the last audible gain (about -34 dB).
        Assert.Less(curve.Evaluate(outer * (1f + 0.5f * Ue2SoundAudibility.RolloffCutoffRampFraction)), 0.011f);
    }

    [Test]
    public void Curve_is_monotonic_non_increasing()
    {
        AnimationCurve curve = Ue2SoundAudibility.BuildRolloffCurve(250f, out float end);
        float previous = curve.Evaluate(0f);
        for (int i = 1; i <= 2000; i++)
        {
            float gain = curve.Evaluate(end * i / 2000f);
            Assert.LessOrEqual(gain, previous + 1e-5f, "gain rises at step " + i);
            previous = gain;
        }
    }

    [TestCase(0f)]
    [TestCase(-5f)]
    [TestCase(float.NaN)]
    public void Missing_radius_is_an_error_not_a_default_curve(float radiusUu)
    {
        Assert.Throws<System.ArgumentException>(() => Ue2SoundAudibility.BuildRolloffCurve(radiusUu, out _));
    }
}
