using NUnit.Framework;

/// <summary>
/// #2453: AnimNotify_AttackShot of a swing sped up by patkspd (Fox_anim/atk01 shot 0.473, MOrc_anim/Atk01_Hand_MOrc
/// shots 0.293 / 0.591) must fire inside the swing. #2455: walk/run footstep notifies (MOrc Run_Hand 0.165 / 0.620,
/// Walk_Hand 0.085 / 0.554) fire on the frame that crosses them, at any locomotion rate.
/// </summary>
public sealed class AnimNotifyTiming2453And2455EditModeTests
{
    static int CountCrossings(float[] notifyTimes, float cycleSeconds, float fps, float rate, int frames, bool freshStartLoops)
    {
        float dt = 1f / fps;
        int fired = 0;
        bool[] done = new bool[notifyTimes.Length];
        bool hasLast = false;
        float last = 0f;
        bool fresh = true;
        for (float t = 0f; t <= cycleSeconds + 1e-6f; t += dt)
        {
            float n = t / cycleSeconds;
            float cycle = AnimNotifyPlaybackWindow.Cycle(n, loop: true);
            bool freshOneShot = fresh && freshStartLoops;
            fresh = false;
            AnimNotifyPlaybackWindow.Result step = AnimNotifyPlaybackWindow.Step(
                hasLast, last, cycle, dt, rate, frames, freshOneShot);
            if (step.Emit)
            {
                float from = step.FromExclusive;
                for (int i = 0; i < notifyTimes.Length; i++)
                {
                    if (done[i])
                        continue;
                    bool hit = step.Wrapped
                        ? (notifyTimes[i] > from + 1e-5f || notifyTimes[i] <= step.ToInclusive + 1e-5f)
                        : (notifyTimes[i] > from + 1e-5f && notifyTimes[i] <= step.ToInclusive + 1e-5f);
                    if (!hasLast)
                        hit = notifyTimes[i] <= step.ToInclusive + 1e-5f && from < 0f;
                    if (hit)
                    {
                        done[i] = true;
                        fired++;
                    }
                }
            }
            last = step.Cursor;
            hasLast = true;
        }
        return fired;
    }

    [TestCase(60f)]
    [TestCase(30f)]
    [TestCase(20f)]
    public void Fox_atk01_shot_fires_when_patkspd_compresses_the_swing(float fps)
    {
        // 55 frames at 30 fps authored (1.833 s) played inside a 0.6 s attack cycle.
        Assert.AreEqual(1, CountCrossings(new[] { 0.4727f }, 0.6f, fps, 30f, 55, true));
    }

    [TestCase(60f)]
    [TestCase(30f)]
    public void MOrc_hand_attack_both_shots_fire_in_a_fast_swing(float fps)
    {
        // 43 frames at 30 fps authored (1.433 s) played inside a 0.5 s attack cycle.
        Assert.AreEqual(2, CountCrossings(new[] { 0.2930f, 0.5907f }, 0.5f, fps, 30f, 43, true));
    }

    [Test]
    public void Sped_up_run_still_fires_both_footstep_notifies()
    {
        // MOrc Run_Hand_MOrc: 20 frames at 20 fps, cycle compressed to 0.4 s by run_speed.
        Assert.AreEqual(2, CountCrossings(new[] { 0.165f, 0.62f }, 0.4f, 30f, 20f, 20, true));
    }

    [Test]
    public void Fresh_looping_attack_clip_fires_notifies_before_a_late_first_sample()
    {
        AnimNotifyPlaybackWindow.Result late = AnimNotifyPlaybackWindow.Step(
            hasLast: false, lastNormalized: 0f, cycle: 0.31f, deltaSeconds: 0.05f, rate: 30f, frameCount: 43, freshOneShot: true);
        Assert.IsTrue(late.Emit);
        Assert.Less(late.FromExclusive, 0.2139f);
        Assert.GreaterOrEqual(late.ToInclusive, 0.2930f);
    }

    [Test]
    public void Mid_cycle_join_without_history_still_skips_passed_notifies()
    {
        AnimNotifyPlaybackWindow.Result join = AnimNotifyPlaybackWindow.Step(
            hasLast: false, lastNormalized: 0f, cycle: 0.6f, deltaSeconds: 0.016f, rate: 30f, frameCount: 43, freshOneShot: false);
        Assert.IsFalse(join.Emit);
    }
}
