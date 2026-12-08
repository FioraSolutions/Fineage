using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// [agent 1] The world-sound policy against the UE2 rule (UDN Sound Reference v2226): full volume inside Radius,
/// 1 / (1 + 0.5 (d - r) / r) outside, inaudible at 100 r, inner = Radius / 52.5 m. Voices compete by volume x
/// attenuation within the 32 channels of l2.ini.
/// </summary>
public sealed class WorldSoundMixEditModeTests
{
    const float UuPerMetre = L2WorldUnits.UuPerMeter;

    // Written out here, not taken from Ue2SoundAudibility, so the test checks the formula and not itself.
    static float Ue2Gain(float distanceMeters, float radiusUu)
    {
        float inner = radiusUu / UuPerMetre;
        if (distanceMeters <= inner)
            return 1f;
        return 1f / (1f + 0.5f * (distanceMeters - inner) / inner);
    }

    [TestCase(0.5f)]
    [TestCase(0.95f)]
    [TestCase(2f)]
    [TestCase(10f)]
    [TestCase(30f)]
    [TestCase(60f)]
    [TestCase(94f)]
    public void Gremlin_voice_follows_the_ue2_curve_at_several_distances(float distance)
    {
        // AnimNotify_Sound of the gremlin Wait/Walk/atk rows: authored Radius 50 uu, inner 0.952 m, cutoff 95.2 m.
        WorldSoundMix.Decision d = WorldSoundMix.Evaluate(distance, 50f, 1f);
        Assert.IsTrue(d.Audible, "distance " + distance);
        Assert.AreEqual(Ue2Gain(distance, 50f), d.Attenuation, 1e-4f);
        Assert.AreEqual(d.Attenuation, d.Priority, 1e-6f);
    }

    [Test]
    public void Inaudible_at_one_hundred_times_the_radius()
    {
        float outer = 50f / UuPerMetre * 100f;
        Assert.IsTrue(WorldSoundMix.Evaluate(outer - 0.5f, 50f, 1f).Audible);
        WorldSoundMix.Decision d = WorldSoundMix.Evaluate(outer + 0.5f, 50f, 1f);
        Assert.IsFalse(d.Audible);
        Assert.AreEqual(WorldSoundMix.ReasonInaudible, d.Reason);
        Assert.AreEqual(0f, d.Attenuation);
    }

    [Test]
    public void Missing_radius_is_its_own_reason_not_a_default()
    {
        foreach (float radius in new[] { 0f, -5f, float.NaN })
        {
            WorldSoundMix.Decision d = WorldSoundMix.Evaluate(3f, radius, 1f);
            Assert.IsFalse(d.Audible);
            Assert.AreEqual(WorldSoundMix.ReasonMissingRadius, d.Reason);
        }
    }

    [Test]
    public void Priority_is_volume_times_attenuation()
    {
        WorldSoundMix.Decision quiet = WorldSoundMix.Evaluate(4f, 80f, 0.25f);
        Assert.AreEqual(0.25f * Ue2Gain(4f, 80f), quiet.Priority, 1e-5f);
    }

    [Test]
    public void Many_far_gremlins_do_not_push_one_near_gremlin_out_of_the_budget()
    {
        // 40 gremlins idling at the spawn, 20 m away, and one gremlin 2 m from the player: the budget is short.
        var voices = new List<KeyValuePair<string, float>>();
        for (int i = 0; i < 40; i++)
            voices.Add(new KeyValuePair<string, float>("far" + i, WorldSoundMix.Evaluate(20f, 50f, 1f).Priority));
        voices.Add(new KeyValuePair<string, float>("near", WorldSoundMix.Evaluate(2f, 50f, 1f).Priority));

        WorldSoundMix.KeepLoudest(voices, v => v.Value, 4);

        Assert.AreEqual(4, voices.Count);
        Assert.AreEqual("near", voices[0].Key);
        Assert.Greater(voices[0].Value, 4f * voices[1].Value, "the near voice must dominate the far crowd");
    }

    [Test]
    public void Whole_crowd_inside_the_channel_budget_is_kept_in_full()
    {
        var voices = new List<float>();
        for (int i = 0; i < WorldSoundMix.Channels; i++)
            voices.Add(0.1f);
        WorldSoundMix.KeepLoudest(voices, v => v, WorldSoundMix.Channels);
        Assert.AreEqual(WorldSoundMix.Channels, voices.Count);
    }

    [Test]
    public void Budget_is_the_ue2_channel_count()
    {
        Assert.AreEqual(32, WorldSoundMix.Channels);
    }

    [Test]
    public void A_loud_far_loop_beats_a_quiet_near_one_because_priority_is_not_distance()
    {
        // Large wave: Radius 150 uu (inner 2.86 m), full volume, 20 m away.
        float wave = WorldSoundMix.Evaluate(20f, 150f, 1f).Priority;
        // Cricket: Radius 80 uu, a tenth of the volume, 10 m away: nearer, but far quieter.
        float cricket = WorldSoundMix.Evaluate(10f, 80f, 0.1f).Priority;
        Assert.Greater(wave, cricket);

        var loops = new List<string> { "cricket", "wave" };
        var priority = new Dictionary<string, float> { { "cricket", cricket }, { "wave", wave } };
        WorldSoundMix.KeepLoudest(loops, id => priority[id], 1);
        Assert.AreEqual("wave", loops[0]);
    }

    [Test]
    public void Equal_priorities_keep_the_earlier_candidate()
    {
        var items = new List<string> { "a", "b", "c" };
        WorldSoundMix.KeepLoudest(items, _ => 1f, 2);
        CollectionAssert.AreEqual(new[] { "a", "b" }, items);
    }

    [Test]
    public void Negative_budget_is_an_error()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() =>
            WorldSoundMix.KeepLoudest(new List<float> { 1f }, v => v, -1));
    }

    [Test]
    public void Ambient_loop_volume_carries_the_setting_and_the_ambient_bus()
    {
        Assert.AreEqual(0.45f, WorldSoundMix.AmbientBusScale, 1e-6f);
        // Fire authored at 250/255, Ambient setting 0.6.
        float authored = 250f / 255f;
        Assert.AreEqual(authored * 0.6f * 0.45f, WorldSoundMix.AmbientLoopVolume(authored, 0.6f), 1e-6f);
        Assert.AreEqual(0f, WorldSoundMix.AmbientLoopVolume(authored, 0f), 1e-6f);
    }
}
