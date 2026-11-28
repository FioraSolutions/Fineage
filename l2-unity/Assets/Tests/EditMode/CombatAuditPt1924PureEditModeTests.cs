using System;
using NUnit.Framework;

/// <summary>
/// [agent 1] Playtest 2026-11-28 19:18-19:24 combat audit: pure rules (no Unity types). Also compiled by /workspace/pipetest.
/// </summary>
public sealed class CombatAuditPt1924PureEditModeTests
{
    [Test]
    public void AnimNotify_Sound_uses_slot_none_and_only_the_attack_voice_holds_talk()
    {
        Assert.AreEqual(Ue2SoundAudibility.SlotNone, Ue2SoundAudibility.SlotForNotifyClass("AnimNotify_Sound"));
        Assert.AreEqual(Ue2SoundAudibility.SlotNone, Ue2SoundAudibility.SlotForNotifyClass("AnimNotify_SwimSound"));
        Assert.AreEqual(Ue2SoundAudibility.SlotTalk, Ue2SoundAudibility.SlotForNotifyClass("AnimNotify_AttackVoice"));
    }

    [Test]
    public void Slot_none_sounds_of_one_actor_mix_instead_of_replacing_each_other()
    {
        // gremlin death: gremlin_death @0.0078 then gremlin_swish @0.047 must both be audible (trace: snd.steal cut the cry).
        var pool = new AudioEmitterPool(maxWorld: 8, maxVoice: 2);
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, 0.5f, 42, Ue2SoundAudibility.SlotNone, out int a, out bool replacedA, out _));
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, 0.5f, 42, Ue2SoundAudibility.SlotNone, out int b, out bool replacedB, out _));
        Assert.IsFalse(replacedA);
        Assert.IsFalse(replacedB, "SLOT_None mixes: the second sound must not replace the first.");
        Assert.AreNotEqual(a, b);
        Assert.AreEqual(2, pool.ActiveWorld);
    }

    [Test]
    public void A_real_slot_still_holds_one_sound_per_actor()
    {
        var pool = new AudioEmitterPool(maxWorld: 8, maxVoice: 2);
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, 0.5f, 42, Ue2SoundAudibility.SlotTalk, out int a, out _, out _));
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, 0.5f, 42, Ue2SoundAudibility.SlotTalk, out int b, out bool replaced, out _));
        Assert.IsTrue(replaced);
        Assert.AreEqual(a, b);
        Assert.AreEqual(1, pool.ActiveWorld);
    }

    [Test]
    public void Fresh_one_shot_clip_fires_every_notify_up_to_a_late_first_sample()
    {
        // gremlin death notifies at 0.0078 / 0.0156 / 0.047; the first observation landed at 0.09 (25 frames/clip).
        AnimNotifyPlaybackWindow.Result late = AnimNotifyPlaybackWindow.Step(
            hasLast: false, lastNormalized: 0f, cycle: 0.09f, deltaSeconds: 0.016f, rate: 30f, frameCount: 60, freshOneShot: true);
        Assert.IsTrue(late.Emit);
        Assert.Less(late.FromExclusive, 0f);
        Assert.AreEqual(0.09f, late.ToInclusive, 1e-5f);
        Assert.AreEqual(0f, late.Span, 1e-6f, "Span 0: no catch-up that keeps only the latest sound.");
        Assert.IsFalse(AnimNotifyPlaybackWindow.ShouldPlayOnlyLatest(late.Span, late.OneFrame));
    }

    [Test]
    public void Mid_cycle_join_of_a_running_clip_does_not_replay_passed_notifies()
    {
        AnimNotifyPlaybackWindow.Result join = AnimNotifyPlaybackWindow.Step(
            hasLast: false, lastNormalized: 0f, cycle: 0.6f, deltaSeconds: 0.016f, rate: 30f, frameCount: 60, freshOneShot: false);
        Assert.IsFalse(join.Emit);
    }

    [Test]
    public void Attack_clip_without_an_attackshot_row_is_a_data_error_not_a_timer()
    {
        Assert.IsTrue(MeleeHitClockRules.AttackClipLacksShot("SpAtk07_1HS_FFighter",
            new[] { "AnimNotify_AttackVoice", "AnimNotify_AttackItem" }));
        Assert.IsTrue(MeleeHitClockRules.AttackClipLacksShot("atk01", null));
    }

    [Test]
    public void Attack_clip_with_a_shot_and_non_attack_clips_are_fine()
    {
        Assert.IsFalse(MeleeHitClockRules.AttackClipLacksShot("atk01",
            new[] { "AnimNotify_Sound", "AnimNotify_AttackShot" }));
        Assert.IsFalse(MeleeHitClockRules.AttackClipLacksShot("Atk01_1HS_FFighter",
            new[] { "AnimNotify_AttackVoice", "AnimNotify_AttackItem", "AnimNotify_AttackShot" }));
        Assert.IsFalse(MeleeHitClockRules.AttackClipLacksShot("atkwait", new string[0]));
        Assert.IsFalse(MeleeHitClockRules.AttackClipLacksShot("death01", new string[0]));
        Assert.IsFalse(MeleeHitClockRules.AttackClipLacksShot("walk", new string[0]));
    }

    [Test]
    public void A_miss_row_does_not_touch_the_soulshot()
    {
        Assert.IsFalse(MeleeHitClockRules.MissRowTouchesSoulshot(miss: true));
        Assert.IsTrue(MeleeHitClockRules.MissRowTouchesSoulshot(miss: false));
    }
}
