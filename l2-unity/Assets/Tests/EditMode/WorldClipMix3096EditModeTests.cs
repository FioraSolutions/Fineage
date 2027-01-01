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
    public void Per_clip_cap_allows_eviction_or_exempt_tiers()
    {
        var distant = Request(ownerId: 42, distance: 50f, basePriority: 0.3f, localPlayerId: LocalHeroId, targetId: 0,
            time: 1f, activeWorld: 0);

        for (int i = 0; i < WorldClipMixPolicy.MaxSimultaneousPerClip; i++)
        {
            var admission = WorldClipMixPolicy.Evaluate(in distant, _ledger);
            Assert.IsTrue(admission.Admit, "admit #" + i);
            _ledger.RegisterPlay(SharedClipId, admission.Tier, distant.DistanceMeters, admission.AdjustedPriority);
        }

        var nearer = Request(ownerId: 43, distance: 5f, basePriority: 0.5f, localPlayerId: LocalHeroId, targetId: 0,
            time: 1f, activeWorld: 4);
        var evicted = WorldClipMixPolicy.Evaluate(in nearer, _ledger);
        Assert.IsTrue(evicted.Admit);
        Assert.AreEqual(WorldClipMixPolicy.ReasonEvict, evicted.Reason);
        Assert.Greater(evicted.EvictPlayId, 0L);

        var hero = Request(ownerId: LocalHeroId, distance: 2f, basePriority: 0.9f, localPlayerId: LocalHeroId,
            targetId: 0, time: 1f, activeWorld: 4);
        var heroAdmission = WorldClipMixPolicy.Evaluate(in hero, _ledger);
        Assert.IsTrue(heroAdmission.Admit, "local hero is cap-exempt");
        Assert.AreEqual(0L, heroAdmission.EvictPlayId);

        var target = Request(ownerId: TargetId, distance: 50f, basePriority: 0.4f, localPlayerId: LocalHeroId,
            targetId: TargetId, time: 1f, activeWorld: 4);
        Assert.IsTrue(WorldClipMixPolicy.Evaluate(in target, _ledger).Admit, "current target is cap-exempt");
    }

    [Test]
    public void Distant_crowd_tier_starts_beyond_nearby_player_radius()
    {
        Assert.Less(WorldClipMixPolicy.NearbyPlayerMaxDistanceMeters, AudioWorldConstants.HearMaxMeters);

        var nearby = Request(99, WorldClipMixPolicy.NearbyPlayerMaxDistanceMeters, 0.5f, LocalHeroId, 0, 1f, 0);
        var distant = Request(99, WorldClipMixPolicy.NearbyPlayerMaxDistanceMeters + 3f, 0.5f, LocalHeroId, 0, 1f, 0);
        Assert.AreEqual(WorldClipMixTier.NearbyPlayer, WorldClipMixPolicy.ResolveTier(in nearby));
        Assert.AreEqual(WorldClipMixTier.DistantCrowd, WorldClipMixPolicy.ResolveTier(in distant));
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
        float mid = WorldClipMixPolicy.NearbyPlayerMaxDistanceMeters + 5f;
        var targetReq = Request(ownerId: TargetId, distance: mid, basePriority: 0.4f, localPlayerId: LocalHeroId,
            targetId: TargetId, time: 1f, activeWorld: 0);
        var crowdReq = Request(ownerId: 99, distance: mid, basePriority: 0.4f, localPlayerId: LocalHeroId,
            targetId: TargetId, time: 1f, activeWorld: 0);

        Assert.AreEqual(WorldClipMixTier.CurrentTarget, WorldClipMixPolicy.ResolveTier(in targetReq));
        Assert.AreEqual(WorldClipMixTier.DistantCrowd, WorldClipMixPolicy.ResolveTier(in crowdReq));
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
        float radiusUu = 50f;
        WorldSoundMix.Decision decision = WorldSoundMix.Evaluate(5f, radiusUu, 1f);

        for (int caster = 1; caster <= 55; caster++)
        {
            var req = Request(ownerId: caster, distance: 5f, decision.Priority, localPlayerId: LocalHeroId,
                targetId: 0, time: 0f, activeWorld: pool.ActiveWorld);
            var admission = WorldClipMixPolicy.Evaluate(in req, _ledger);
            if (!admission.Admit)
            {
                if (admission.Reason == WorldClipMixPolicy.ReasonPerClipCap)
                    refusedCap++;
                continue;
            }

            if (admission.EvictPlayId != 0)
                _ledger.UnregisterPlay(admission.EvictPlayId);

            if (!pool.TryClaim(AudioCategory.Sfx, admission.AdjustedPriority, caster, Ue2SoundAudibility.SlotMisc,
                    out _, out _, out _))
                continue;

            _ledger.RegisterPlay(SharedClipId, admission.Tier, req.DistanceMeters, admission.AdjustedPriority);
            admitted++;
        }

        Assert.LessOrEqual(admitted, WorldClipMixPolicy.MaxSimultaneousPerClip);
        Assert.Greater(refusedCap, 40, "identical clip mass cast must hit per-clip cap");
        Assert.AreEqual(admitted, pool.ActiveWorld);
    }

    [Test]
    public void Small_party_sizes_keep_unity_crowd_gain()
    {
        for (int voices = 1; voices <= 8; voices++)
        {
            Assert.AreEqual(1f, WorldClipMixPolicy.CrowdOutputGainScale(voices, WorldClipMixTier.DistantCrowd), 1e-5f,
                "voices=" + voices);
        }
    }

    [Test]
    public void Full_world_pool_reaches_min_crowd_gain_floor()
    {
        float atPool = WorldClipMixPolicy.CrowdOutputGainScale(
            WorldClipMixPolicy.ReferenceWorldVoicePool, WorldClipMixTier.DistantCrowd);
        Assert.AreEqual(WorldClipMixPolicy.MinCrowdOutputGain, atPool, 0.02f,
            "tuned for " + WorldClipMixPolicy.ReferenceWorldVoicePool + " voice pool");
        Assert.Less(
            WorldClipMixPolicy.CrowdGainSoftStartVoices / (float)WorldClipMixPolicy.ReferenceWorldVoicePool,
            WorldClipMixPolicy.MinCrowdOutputGain);
    }

    [Test]
    public void Player_count_gain_table_for_measurement_baseline()
    {
        // Documented baseline for playtest comparison (1 / 10 / 50 casters, distant tier).
        Assert.AreEqual(1f, WorldClipMixPolicy.CrowdOutputGainScale(1, WorldClipMixTier.DistantCrowd), 1e-5f);
        Assert.AreEqual(
            WorldClipMixPolicy.CrowdGainSoftStartVoices / 10f,
            WorldClipMixPolicy.CrowdOutputGainScale(10, WorldClipMixTier.DistantCrowd),
            1e-5f);
        float fifty = WorldClipMixPolicy.CrowdOutputGainScale(50, WorldClipMixTier.DistantCrowd);
        Assert.AreEqual(WorldClipMixPolicy.MinCrowdOutputGain, fifty, 1e-5f);
    }

    [Test]
    public void Full_pool_nearby_player_cannot_steal_current_target_voice_slot()
    {
        var pool = new AudioEmitterPool(maxWorld: 2, maxVoice: 1);
        float radiusUu = 50f;
        WorldSoundMix.Decision crowdDecision = WorldSoundMix.Evaluate(20f, radiusUu, 1f);
        WorldSoundMix.Decision nearbyDecision = WorldSoundMix.Evaluate(3f, radiusUu, 1f);

        var crowdReq = Request(10, 20f, crowdDecision.Priority, LocalHeroId, TargetId, 1f, 0);
        var targetReq = Request(TargetId, 20f, crowdDecision.Priority * 0.5f, LocalHeroId, TargetId, 1f, 0);
        var nearbyReq = Request(99, 3f, nearbyDecision.Priority, LocalHeroId, TargetId, 1f, 0);

        var crowdAdmission = WorldClipMixPolicy.Evaluate(in crowdReq, _ledger);
        var targetAdmission = WorldClipMixPolicy.Evaluate(in targetReq, _ledger);
        var nearbyAdmission = WorldClipMixPolicy.Evaluate(in nearbyReq, _ledger);

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, crowdAdmission.AdjustedPriority, 10, Ue2SoundAudibility.SlotMisc,
            crowdAdmission.Tier, out int crowdSlot, out _, out _));
        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, targetAdmission.AdjustedPriority, TargetId, Ue2SoundAudibility.SlotMisc,
            targetAdmission.Tier, out int targetSlot, out _, out _));
        Assert.AreEqual(2, pool.ActiveWorld);

        Assert.IsTrue(pool.TryClaim(
            AudioCategory.Sfx, nearbyAdmission.AdjustedPriority, 99, Ue2SoundAudibility.SlotMisc,
            nearbyAdmission.Tier, out int stolenSlot, out bool stole, out bool rejected));
        Assert.IsTrue(stole);
        Assert.IsFalse(rejected);
        Assert.AreEqual(crowdSlot, stolenSlot, "nearby steals the crowd slot, not the current target");
        Assert.AreEqual(TargetId, pool.OwnerIdOf(AudioCategory.Sfx, targetSlot));
        Assert.AreEqual(WorldClipMixTier.CurrentTarget, pool.MixTierOf(AudioCategory.Sfx, targetSlot));
    }

    [Test]
    public void Voice_category_skips_mix_limits()
    {
        Assert.IsTrue(WorldClipMixPolicy.IsMixLimitExemptCategory(AudioCategory.Voice));
    }
}