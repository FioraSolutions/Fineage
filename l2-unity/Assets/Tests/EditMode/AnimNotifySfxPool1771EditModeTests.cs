using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Regression locks for <see href="https://github.com/FioraSolutions/Fineage/issues/1771"/>.
/// Anim-notify world clips must pass the UE2 audibility gate before claiming a pooled voice,
/// steal instead of logging pool exhaustion, and must not hitch-replay skipped notifies.
/// </summary>
public sealed class AnimNotifySfxPool1771EditModeTests
{
    [TearDown]
    public void TearDown() => AudioErrorThrottle.ClearForTests();

    /// <summary>
    /// Mirrors <see cref="AudioService.PlayClipAt"/>: evaluate distance, then claim the pool only when audible.
    /// </summary>
    [Test]
    public void Inaudible_world_clip_is_rejected_before_emitter_pool_claim()
    {
        var pool = new AudioEmitterPool(maxWorld: 1, maxVoice: 1);
        const float radiusUu = 30f;
        float beyond = Ue2SoundAudibility.OuterRadiusMeters(radiusUu) + 2f;

        WorldSoundMix.Decision inaudible = WorldSoundMix.Evaluate(beyond, radiusUu, 1f);
        Assert.IsFalse(inaudible.Audible);
        Assert.AreEqual(WorldSoundMix.ReasonInaudible, inaudible.Reason);
        Assert.AreEqual(0, pool.ActiveWorld);

        WorldSoundMix.Decision near = WorldSoundMix.Evaluate(0f, radiusUu, 1f);
        Assert.IsTrue(near.Audible);
        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, near.Priority, ownerId: 99, Ue2SoundAudibility.SlotNone,
            out _, out bool replaced, out _));
        Assert.IsFalse(replaced);
        Assert.AreEqual(1, pool.ActiveWorld);

        inaudible = WorldSoundMix.Evaluate(beyond, radiusUu, 1f);
        Assert.IsFalse(inaudible.Audible);
        Assert.AreEqual(1, pool.ActiveWorld, "Past cutoff must not allocate another voice.");
    }

    [Test]
    public void Full_pool_steals_quieter_voice_instead_of_pool_exhausted_error_path()
    {
        var pool = new AudioEmitterPool(maxWorld: 2, maxVoice: 1);
        const float radiusUu = 50f;
        float farDistance = Ue2SoundAudibility.InnerRadiusMeters(radiusUu) * 8f;

        WorldSoundMix.Decision quiet = WorldSoundMix.Evaluate(farDistance, radiusUu, 0.5f);
        WorldSoundMix.Decision loud = WorldSoundMix.Evaluate(0f, radiusUu, 1f);
        Assert.Greater(loud.Priority, quiet.Priority);

        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, quiet.Priority, 1, Ue2SoundAudibility.SlotNone, out int quietSlot, out _, out _));
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, quiet.Priority, 2, Ue2SoundAudibility.SlotNone, out _, out _, out _));
        Assert.AreEqual(2, pool.ActiveWorld);

        Assert.IsFalse(pool.TryClaim(
            AudioCategory.Sfx, quiet.Priority * 0.5f, 3, Ue2SoundAudibility.SlotNone,
            out _, out _, out bool rejected));
        Assert.IsTrue(rejected);
        Assert.AreEqual(2, pool.ActiveWorld);

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, loud.Priority, 4, Ue2SoundAudibility.SlotNone,
            out int stolenSlot, out bool stole, out rejected));
        Assert.IsTrue(stole);
        Assert.IsFalse(rejected);
        Assert.AreEqual(quietSlot, stolenSlot);
        Assert.AreEqual(2, pool.ActiveWorld);
    }

    [Test]
    public void Hitch_jump_does_not_emit_skipped_anim_notify_range()
    {
        AnimNotifyPlaybackWindow.Result hitch = AnimNotifyPlaybackWindow.Step(
            hasLast: true, lastNormalized: 0.05f, cycle: 0.95f, deltaSeconds: 0.016f, rate: 30f, frameCount: 30);
        Assert.IsFalse(hitch.Emit);
        Assert.AreEqual(0.95f, hitch.Cursor, 0.0001f);
    }

    [Test]
    public void Audio_errors_deduplicate_per_key()
    {
        Assert.IsTrue(AudioErrorThrottle.TryEmit("clip:missing", 0f, once: true, out _));
        Assert.IsFalse(AudioErrorThrottle.TryEmit("clip:missing", 5f, once: true, out _));

        Assert.IsTrue(AudioErrorThrottle.TryEmit("pool-stress", 0f, once: false, out _));
        Assert.IsFalse(AudioErrorThrottle.TryEmit("pool-stress", 0.25f, once: false, out _));
        Assert.IsTrue(AudioErrorThrottle.TryEmit("pool-stress", 1f, once: false, out string suffix));
        StringAssert.Contains("repeated", suffix);
    }

    [Test]
    public void PlayClipAt_world_path_never_logs_emitter_pool_exhausted()
    {
        string clipPlay = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Audio/AudioService.ClipPlay.cs"));
        Assert.IsFalse(clipPlay.Contains("FormatPoolExhaustedError"),
            "World one-shots steal or reject quietly; pool exhaustion must not log stack traces.");
        StringAssert.Contains("WorldSoundMix.Evaluate", clipPlay);
        StringAssert.Contains("TryClaim", clipPlay);
    }
}