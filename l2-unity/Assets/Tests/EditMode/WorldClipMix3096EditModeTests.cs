using NUnit.Framework;
using UnityEngine;

/// <summary>#3096 PR2 — per-clip cap, tier priority boost, crowd gain under mass cast bursts.</summary>
public sealed class WorldClipMix3096EditModeTests
{
    const int SharedClipId = 424242;
    const int LocalHeroId = 1001;
    const int TargetId = 2002;

    WorldClipMixLedger _ledger;

    [SetUp]
    public void SetUp() => _ledger = new WorldClipMixLedger();

    static WorldClipMixPolicy.WorldClipMixRequest Request(
        int ownerId,
        float distance,
        float basePriority,
        int localPlayerId,
        int targetId,
        float time,
        int activeWorld,
        int clipId = SharedClipId,
        AudioCategory category = AudioCategory.Sfx)
    {
        return new WorldClipMixPolicy.WorldClipMixRequest(
            clipId, ownerId, category, distance, basePriority, localPlayerId, targetId, time, activeWorld);
    }

    [Test]
    public void Per_clip_cap_rejects_fifth_simultaneous_copy_but_keeps_local_hero()
    {
        var distant = Request(ownerId: 42, distance: 50f, basePriority: 0.3f, localPlayerId: LocalHeroId, targetId: 0,
            time: 1f, activeWorld: 0);

        int admitted = 0;
        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
        {
            var admission = WorldClipMixPolicy.Evaluate(in distant, _ledger);
            Assert.IsTrue(admission.Admit, "admit #" + i);
            _ledger.RegisterPlay(SharedClipId, distant.TimeUnscaled);
            admitted++;
        }

        var blocked = WorldClipMixPolicy.Evaluate(in distant, _ledger);
        Assert.IsFalse(blocked.Admit);
        Assert.AreEqual(WorldClipMixPolicy.ReasonPerClipCap, blocked.Reason);
        Assert.AreEqual(admitted, WorldClipMixPolicy.MaxSimultaneousPerClip);

        var hero = Request(ownerId: LocalHeroId, distance: 2f, basePriority: 0.9f, localPlayerId: LocalHeroId,
            targetId: 0, time: 1f, activeWorld: admitted);
        var heroAdmission = WorldClipMixPolicy.Evaluate(in hero, _ledger);
        Assert.IsTrue(heroAdmission.Admit, "local hero bypasses per-clip cap");
        Assert.AreEqual(WorldClipMixTier.LocalHero, heroAdmission.Tier);
    }

    [Test]
    public void Burst_window_blocks_starts_beyond_cap_within_eighty_ms()
    {
        var req = Request(ownerId: 7, distance: 40f, basePriority: 0.2f, localPlayerId: 0, targetId: 0, time: 0f,
            activeWorld: 0);

        for (int i = 0; i < WorldClipMixPolicy.MaxBurstStartsPerClipPerWindow; i++)
        {
            float t = i * 0.01f;
            var burstReq = Request(req.OwnerId, req.DistanceMeters, req.BasePriority, 0, 0, t, 0);
            Assert.IsTrue(WorldClipMixPolicy.Evaluate(in burstReq, _ledger).Admit);
            _ledger.RegisterPlay(SharedClipId, t);
            _ledger.UnregisterPlay(SharedClipId, t);
        }

        var overBurst = Request(req.OwnerId, req.DistanceMeters, req.BasePriority, 0, 0, 0.05f, 0);
        var blocked = WorldClipMixPolicy.Evaluate(in overBurst, _ledger);
        Assert.IsFalse(blocked.Admit);
        Assert.AreEqual(WorldClipMixPolicy.ReasonBurstCap, blocked.Reason);

        var afterWindow = Request(req.OwnerId, req.DistanceMeters, req.BasePriority, 0, 0,
            WorldClipMixPolicy.BurstWindowSeconds + 0.01f, 0);
        Assert.IsTrue(WorldClipMixPolicy.Evaluate(in afterWindow, _ledger).Admit);
    }

    [Test]
    public void Tier_priority_boost_preserves_local_hero_over_distant_crowd_in_pool()
    {
        var pool = new AudioEmitterPool(maxWorld: 2, maxVoice: 1);
        float radiusUu = 50f;
        WorldSoundMix.Decision crowdDecision = WorldSoundMix.Evaluate(40f, radiusUu, 1f);

        var crowdReq = Request(ownerId: 10, distance: 40f, crowdDecision.Priority, localPlayerId: LocalHeroId,
            targetId: 0, time: 1f, activeWorld: 0);
        var crowdAdmission = WorldClipMixPolicy.Evaluate(in crowdReq, _ledger);
        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, crowdAdmission.AdjustedPriority, 10, Ue2SoundAudibility.SlotMisc,
            out _, out _, out _));

        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, crowdAdmission.AdjustedPriority, 11, Ue2SoundAudibility.SlotMisc,
            out _, out _, out _));
        Assert.AreEqual(2, pool.ActiveWorld);

        WorldSoundMix.Decision heroDecision = WorldSoundMix.Evaluate(2f, radiusUu, 1f);
        var heroReq = Request(ownerId: LocalHeroId, distance: 2f, heroDecision.Priority, localPlayerId: LocalHeroId,
            targetId: 0, time: 1f, activeWorld: 2);
        var heroAdmission = WorldClipMixPolicy.Evaluate(in heroReq, _ledger);
        Assert.Greater(heroAdmission.AdjustedPriority, crowdAdmission.AdjustedPriority);

        Assert.IsTrue(pool.TryClaim(AudioCategory.Sfx, heroAdmission.AdjustedPriority, LocalHeroId,
            Ue2SoundAudibility.SlotMisc, out int stolen, out bool stole, out bool rejected));
        Assert.IsTrue(stole);
        Assert.IsFalse(rejected);

        var anotherCrowd = WorldClipMixPolicy.Evaluate(in crowdReq, _ledger);
        Assert.IsFalse(pool.TryClaim(AudioCategory.Sfx, anotherCrowd.AdjustedPriority, 12, Ue2SoundAudibility.SlotMisc,
            out _, out _, out rejected));
        Assert.IsTrue(rejected);
    }

    [Test]
    public void Current_target_gets_higher_tier_than_distant_caster()
    {
        var targetReq = Request(ownerId: TargetId, distance: 15f, basePriority: 0.4f, localPlayerId: LocalHeroId,
            targetId: TargetId, time: 1f, activeWorld: 0);
        var crowdReq = Request(ownerId: 99, distance: 15f, basePriority: 0.4f, localPlayerId: LocalHeroId,
            targetId: TargetId, time: 1f, activeWorld: 0);

        Assert.AreEqual(WorldClipMixTier.CurrentTarget, WorldClipMixPolicy.ResolveTier(in targetReq));
        Assert.AreEqual(WorldClipMixTier.NearbyPlayer, WorldClipMixPolicy.ResolveTier(in crowdReq));
        Assert.Greater(
            WorldClipMixPolicy.Evaluate(in targetReq, _ledger).AdjustedPriority,
            WorldClipMixPolicy.Evaluate(in crowdReq, _ledger).AdjustedPriority);
    }

    [Test]
    public void Mass_cast_burst_stays_stable_with_fifty_requests()
    {
        var pool = new AudioEmitterPool(maxWorld: 24, maxVoice: 3);
        int admitted = 0;
        int refusedCap = 0;
        int refusedPool = 0;
        float radiusUu = 50f;
        WorldSoundMix.Decision decision = WorldSoundMix.Evaluate(5f, radiusUu, 1f);

        for (int caster = 1; caster <= 55; caster++)
        {
            var req = Request(ownerId: caster, distance: 5f, decision.Priority, localPlayerId: LocalHeroId,
                targetId: 0, time: 0f, activeWorld: pool.ActiveWorld);
            var admission = WorldClipMixPolicy.Evaluate(in req, _ledger);
            if (!admission.Admit)
            {
                if (admission.Reason == WorldClipMixPolicy.ReasonPerClipCap
                    || admission.Reason == WorldClipMixPolicy.ReasonBurstCap)
                    refusedCap++;
                continue;
            }

            if (!pool.TryClaim(AudioCategory.Sfx, admission.AdjustedPriority, caster, Ue2SoundAudibility.SlotMisc,
                    out _, out _, out _))
            {
                refusedPool++;
                continue;
            }

            _ledger.RegisterPlay(SharedClipId, 0f);
            admitted++;
        }

        Assert.LessOrEqual(admitted, WorldClipMixPolicy.MaxSimultaneousPerClip);
        Assert.Greater(refusedCap, 40, "identical clip mass cast must hit per-clip / burst caps");
        Assert.AreEqual(admitted, pool.ActiveWorld);

        float crowdGain = WorldClipMixPolicy.CrowdOutputGainScale(pool.ActiveWorld, WorldClipMixTier.DistantCrowd);
        Assert.LessOrEqual(crowdGain, 1f);
        Assert.GreaterOrEqual(crowdGain, WorldClipMixPolicy.MinCrowdOutputGain);
        Assert.AreEqual(1f, WorldClipMixPolicy.CrowdOutputGainScale(pool.ActiveWorld, WorldClipMixTier.LocalHero));
    }

    [Test]
    public void Crowd_gain_scales_down_when_active_voices_exceed_soft_start()
    {
        int hot = WorldClipMixPolicy.CrowdGainSoftStartVoices + 10;
        float distant = WorldClipMixPolicy.CrowdOutputGainScale(hot, WorldClipMixTier.DistantCrowd);
        float hero = WorldClipMixPolicy.CrowdOutputGainScale(hot, WorldClipMixTier.LocalHero);
        Assert.Less(distant, 1f);
        Assert.AreEqual(1f, hero);
    }
}