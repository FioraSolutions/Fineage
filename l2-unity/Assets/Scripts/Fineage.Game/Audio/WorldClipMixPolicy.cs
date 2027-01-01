using System;
using UnityEngine;

/// <summary>
/// Admit/deny and gain scaling for pooled world clips (#3096): per-clip concurrency with eviction,
/// tier priority boost, and soft crowd gain when many voices are active. Configuration is explicit;
/// callers pass context in <see cref="WorldClipMixRequest"/>.
/// </summary>
public static class WorldClipMixPolicy
{
    /// <summary>Max simultaneous capped copies of one <see cref="AudioClip"/> instance.</summary>
    public const int MaxSimultaneousPerClip = 4;

    /// <summary>
    /// Non-hero player casts within this horizontal range use <see cref="WorldClipMixTier.NearbyPlayer"/>.
    /// Intentionally below <see cref="AudioWorldConstants.HearMaxMeters"/> (28m): spawn crowds at 15–25m stay
    /// <see cref="WorldClipMixTier.DistantCrowd"/> while party / duel range (&lt;12m) keeps priority.
    /// </summary>
    public const float NearbyPlayerMaxDistanceMeters = 12f;

    /// <summary>
    /// World one-shots begin soft gain scaling above this count (<see cref="AudioEmitterPool.DefaultMaxWorldOneShots"/> is 24).
    /// At or below this count, party-sized groups (5–8) keep unity gain.
    /// </summary>
    public const int CrowdGainSoftStartVoices = 8;

    /// <summary>Floor for crowd output gain on the lowest tier at full pool load.</summary>
    public const float MinCrowdOutputGain = 0.35f;

    /// <summary>Unity + Fineage default world emitter pool; crowd curve is tuned against this.</summary>
    public const int ReferenceWorldVoicePool = AudioEmitterPool.DefaultMaxWorldOneShots;

    public const float LocalHeroPriorityMultiplier = 8f;
    public const float CurrentTargetPriorityMultiplier = 5f;
    public const float NearbyPlayerPriorityMultiplier = 2.5f;
    public const float DistantCrowdPriorityMultiplier = 1f;
    public const float AmbientMobPriorityMultiplier = 0.5f;

    public const string ReasonAdmitted = "mix-admitted";
    public const string ReasonPerClipCap = "per-clip-cap";
    public const string ReasonEvict = "mix-evict";

    public readonly struct WorldClipMixRequest
    {
        public WorldClipMixRequest(
            int clipInstanceId,
            int ownerId,
            AudioCategory category,
            float distanceMeters,
            float basePriority,
            int localPlayerId,
            int currentTargetId,
            float timeUnscaled,
            int activeWorldVoices)
        {
            ClipInstanceId = clipInstanceId;
            OwnerId = ownerId;
            Category = category;
            DistanceMeters = distanceMeters;
            BasePriority = basePriority;
            LocalPlayerId = localPlayerId;
            CurrentTargetId = currentTargetId;
            TimeUnscaled = timeUnscaled;
            ActiveWorldVoices = activeWorldVoices;
        }

        public int ClipInstanceId { get; }
        public int OwnerId { get; }
        public AudioCategory Category { get; }
        public float DistanceMeters { get; }
        public float BasePriority { get; }
        public int LocalPlayerId { get; }
        public int CurrentTargetId { get; }
        public float TimeUnscaled { get; }
        public int ActiveWorldVoices { get; }
    }

    public readonly struct WorldClipMixAdmission
    {
        public WorldClipMixAdmission(
            bool admit,
            WorldClipMixTier tier,
            float adjustedPriority,
            float outputGainScale,
            string reason,
            long evictPlayId)
        {
            Admit = admit;
            Tier = tier;
            AdjustedPriority = adjustedPriority;
            OutputGainScale = outputGainScale;
            Reason = reason;
            EvictPlayId = evictPlayId;
        }

        public bool Admit { get; }
        public WorldClipMixTier Tier { get; }
        public float AdjustedPriority { get; }
        public float OutputGainScale { get; }
        public string Reason { get; }
        public long EvictPlayId { get; }
    }

    public static bool IsMixLimitExemptCategory(AudioCategory category) =>
        category == AudioCategory.Voice;

    public static bool IsCapExemptTier(WorldClipMixTier tier) =>
        tier == WorldClipMixTier.LocalHero || tier == WorldClipMixTier.CurrentTarget;

    public static WorldClipMixTier ResolveTier(in WorldClipMixRequest request)
    {
        if (request.Category == AudioCategory.Ambient)
            return WorldClipMixTier.AmbientMob;

        if (request.OwnerId != 0 && request.OwnerId == request.LocalPlayerId)
            return WorldClipMixTier.LocalHero;

        if (request.OwnerId != 0 && request.CurrentTargetId > 0 && request.OwnerId == request.CurrentTargetId)
            return WorldClipMixTier.CurrentTarget;

        if (request.DistanceMeters <= NearbyPlayerMaxDistanceMeters)
            return WorldClipMixTier.NearbyPlayer;

        return WorldClipMixTier.DistantCrowd;
    }

    public static float TierPriorityMultiplier(WorldClipMixTier tier)
    {
        switch (tier)
        {
            case WorldClipMixTier.LocalHero: return LocalHeroPriorityMultiplier;
            case WorldClipMixTier.CurrentTarget: return CurrentTargetPriorityMultiplier;
            case WorldClipMixTier.NearbyPlayer: return NearbyPlayerPriorityMultiplier;
            case WorldClipMixTier.DistantCrowd: return DistantCrowdPriorityMultiplier;
            case WorldClipMixTier.AmbientMob: return AmbientMobPriorityMultiplier;
            default:
                throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown mix tier.");
        }
    }

    public static WorldClipMixAdmission Evaluate(in WorldClipMixRequest request, WorldClipMixLedger ledger)
    {
        if (ledger == null)
            throw new ArgumentNullException(nameof(ledger));

        WorldClipMixTier tier = ResolveTier(in request);
        float multiplier = TierPriorityMultiplier(tier);
        float adjusted = request.BasePriority * multiplier;
        float outputGain = CrowdOutputGainScale(request.ActiveWorldVoices, tier);

        if (IsCapExemptTier(tier))
            return new WorldClipMixAdmission(true, tier, adjusted, outputGain, ReasonAdmitted, evictPlayId: 0);

        if (ledger.CappedActiveCountForClip(request.ClipInstanceId) < MaxSimultaneousPerClip)
            return new WorldClipMixAdmission(true, tier, adjusted, outputGain, ReasonAdmitted, evictPlayId: 0);

        if (ledger.TryFindEvictionVictim(
                request.ClipInstanceId, tier, request.DistanceMeters, adjusted, out long evictId))
            return new WorldClipMixAdmission(true, tier, adjusted, outputGain, ReasonEvict, evictId);

        return new WorldClipMixAdmission(false, tier, 0f, 1f, ReasonPerClipCap, evictPlayId: 0);
    }

    public static bool IncomingBeatsExisting(
        WorldClipMixTier incomingTier,
        float incomingDistanceMeters,
        float incomingAdjustedPriority,
        WorldClipMixTier existingTier,
        float existingDistanceMeters,
        float existingAdjustedPriority)
    {
        if (IsCapExemptTier(existingTier))
            return false;

        if (incomingTier < existingTier)
            return true;
        if (incomingTier > existingTier)
            return false;
        if (incomingDistanceMeters + 0.01f < existingDistanceMeters)
            return true;
        if (incomingDistanceMeters > existingDistanceMeters + 0.01f)
            return false;
        return incomingAdjustedPriority > existingAdjustedPriority + 1e-6f;
    }

    /// <summary>
    /// Inverse voice-count scaling for tiers that may be trimmed under siege load. Hero, target, and voice keep full scale.
    /// </summary>
    public static float CrowdOutputGainScale(int activeWorldVoices, WorldClipMixTier tier)
    {
        if (activeWorldVoices <= CrowdGainSoftStartVoices)
            return 1f;

        float raw = CrowdGainSoftStartVoices / (float)activeWorldVoices;
        raw = Mathf.Clamp(raw, MinCrowdOutputGain, 1f);

        switch (tier)
        {
            case WorldClipMixTier.LocalHero:
            case WorldClipMixTier.CurrentTarget:
                return 1f;
            case WorldClipMixTier.NearbyPlayer:
                return Mathf.Lerp(raw, 1f, 0.5f);
            default:
                return raw;
        }
    }
}