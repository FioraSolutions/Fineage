using System;
using UnityEngine;

/// <summary>
/// Admit/deny and gain scaling for pooled world clips (#3096): per-clip concurrency, tier priority boost,
/// and soft crowd gain when many voices are active. Configuration is explicit; callers pass context in
/// <see cref="WorldClipMixRequest"/>.
/// </summary>
public static class WorldClipMixPolicy
{
    /// <summary>Max simultaneous copies of one <see cref="AudioClip"/> instance.</summary>
    public const int MaxSimultaneousPerClip = 4;

    /// <summary>Sliding window for burst starts of the same clip (seconds).</summary>
    public const float BurstWindowSeconds = 0.08f;

    /// <summary>Max play starts per clip inside <see cref="BurstWindowSeconds"/>.</summary>
    public const int MaxBurstStartsPerClipPerWindow = 4;

    /// <summary>Active world voices above this begin crowd gain scaling (soft limiter).</summary>
    public const int CrowdGainSoftStartVoices = 14;

    /// <summary>Floor for crowd output gain on the lowest tier.</summary>
    public const float MinCrowdOutputGain = 0.35f;

    /// <summary>Horizontal distance at or below which a non-hero player cast is <see cref="WorldClipMixTier.NearbyPlayer"/>.</summary>
    public const float NearbyPlayerMaxDistanceMeters = AudioWorldConstants.HearMaxMeters;

    public const float LocalHeroPriorityMultiplier = 8f;
    public const float CurrentTargetPriorityMultiplier = 5f;
    public const float NearbyPlayerPriorityMultiplier = 2.5f;
    public const float DistantCrowdPriorityMultiplier = 1f;
    public const float AmbientMobPriorityMultiplier = 0.5f;

    public const string ReasonAdmitted = "mix-admitted";
    public const string ReasonPerClipCap = "per-clip-cap";
    public const string ReasonBurstCap = "burst-cap";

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
            string reason)
        {
            Admit = admit;
            Tier = tier;
            AdjustedPriority = adjustedPriority;
            OutputGainScale = outputGainScale;
            Reason = reason;
        }

        public bool Admit { get; }
        public WorldClipMixTier Tier { get; }
        public float AdjustedPriority { get; }
        public float OutputGainScale { get; }
        public string Reason { get; }
    }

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
        if (tier != WorldClipMixTier.LocalHero)
        {
            if (ledger.ActiveCountForClip(request.ClipInstanceId) >= MaxSimultaneousPerClip)
                return new WorldClipMixAdmission(false, tier, 0f, 1f, ReasonPerClipCap);

            if (ledger.BurstStartsInWindow(request.ClipInstanceId, request.TimeUnscaled) >= MaxBurstStartsPerClipPerWindow)
                return new WorldClipMixAdmission(false, tier, 0f, 1f, ReasonBurstCap);
        }

        float multiplier = TierPriorityMultiplier(tier);
        float adjusted = request.BasePriority * multiplier;
        float outputGain = CrowdOutputGainScale(request.ActiveWorldVoices, tier);
        return new WorldClipMixAdmission(true, tier, adjusted, outputGain, ReasonAdmitted);
    }

    /// <summary>
    /// Inverse voice-count scaling for tiers that may be trimmed under siege load. Hero/target keep full scale.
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