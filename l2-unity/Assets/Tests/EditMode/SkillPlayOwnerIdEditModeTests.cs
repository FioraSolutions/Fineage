using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3096 PR1: skill one-shots route caster <c>ownerId</c> through InterludeSfx into the UE2 pool slot model.
/// </summary>
public sealed class SkillPlayOwnerIdEditModeTests
{
    static readonly AudioClip StubClip = AudioClip.Create("skill-owner-stub", 800, 1, 8000, false);

    Action<AudioClip, Vector3, AudioCategory, float, bool, int, int, float> _prevRanged;

    [SetUp]
    public void SetUp() => _prevRanged = InterludeSfxBridge.PlayClipAtRanged;

    [TearDown]
    public void TearDown() => InterludeSfxBridge.PlayClipAtRanged = _prevRanged;

    [Test]
    public void InterludeSfx_PlayAt_forwards_owner_id_slot_and_radius()
    {
        int owner = -1;
        int slot = -1;
        float radius = 0f;
        InterludeSfxBridge.PlayClipAtRanged = (clip, pos, category, vol, listener, ownerId, soundSlot, innerRadiusUu) =>
        {
            owner = ownerId;
            slot = soundSlot;
            radius = innerRadiusUu;
        };

        InterludeSfx.PlayAt(StubClip, new Vector3(1f, 0f, 2f), 0.8f, listener: false, innerRadiusUu: 80f, ownerId: 42001);

        Assert.AreEqual(42001, owner);
        Assert.AreEqual(Ue2SoundAudibility.SlotMisc, slot);
        Assert.AreEqual(80f, radius, 0.01f);
    }

    [Test]
    public void Distinct_casters_with_slot_misc_do_not_replace_each_other_in_emitter_pool()
    {
        var pool = new AudioEmitterPool(maxWorld: 8, maxVoice: 2);
        const float priority = 0.55f;

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, priority, ownerId: 1001, Ue2SoundAudibility.SlotMisc,
            out int slotA, out bool replacedA, out _));
        Assert.IsFalse(replacedA, "first caster claims a free voice");

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, priority, ownerId: 1002, Ue2SoundAudibility.SlotMisc,
            out int slotB, out bool replacedB, out _));
        Assert.IsFalse(replacedB, "second caster must not replace the first on SlotMisc");
        Assert.AreNotEqual(slotA, slotB);

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, priority * 1.1f, ownerId: 1001, Ue2SoundAudibility.SlotMisc,
            out int slotA2, out bool replacedSame, out _));
        Assert.IsTrue(replacedSame, "same caster + slot replaces prior voice");
        Assert.AreEqual(slotA, slotA2);
    }

    [Test]
    public void Unity_clip_mix_metrics_record_owner_id_and_pool_depth()
    {
        long before = UnityClipMixMetrics.WorldPlayAttempts;
        UnityClipMixMetrics.RecordWorldPlayAttempt(ownerId: 77, activeWorld: 3, activeVoice: 1);
        Assert.AreEqual(before + 1, UnityClipMixMetrics.WorldPlayAttempts);
        Assert.AreEqual(3, UnityClipMixMetrics.LastActiveWorldVoices);
        Assert.AreEqual(1, UnityClipMixMetrics.LastActiveVoiceVoices);
        Assert.Greater(UnityClipMixMetrics.WorldPlaysWithOwnerId, 0L);
    }
}