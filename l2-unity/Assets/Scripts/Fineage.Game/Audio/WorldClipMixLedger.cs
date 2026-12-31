using System.Collections.Generic;

/// <summary>Tracks active per-clip plays for cap and eviction in <see cref="WorldClipMixPolicy"/> (#3096).</summary>
public sealed class WorldClipMixLedger
{
    public readonly struct ActivePlay
    {
        public ActivePlay(long playId, int clipInstanceId, WorldClipMixTier tier, float distanceMeters, float adjustedPriority)
        {
            PlayId = playId;
            ClipInstanceId = clipInstanceId;
            Tier = tier;
            DistanceMeters = distanceMeters;
            AdjustedPriority = adjustedPriority;
        }

        public long PlayId { get; }
        public int ClipInstanceId { get; }
        public WorldClipMixTier Tier { get; }
        public float DistanceMeters { get; }
        public float AdjustedPriority { get; }
    }

    sealed class ClipState
    {
        public readonly List<long> PlayIds = new List<long>(8);
    }

    readonly Dictionary<long, ActivePlay> _plays = new Dictionary<long, ActivePlay>(128);
    readonly Dictionary<int, ClipState> _byClip = new Dictionary<int, ClipState>(64);
    long _nextPlayId = 1;

    public int ActiveCountForClip(int clipInstanceId)
    {
        if (clipInstanceId == 0)
            return 0;
        return _byClip.TryGetValue(clipInstanceId, out ClipState state) ? state.PlayIds.Count : 0;
    }

    public int CappedActiveCountForClip(int clipInstanceId)
    {
        if (clipInstanceId == 0 || !_byClip.TryGetValue(clipInstanceId, out ClipState state))
            return 0;

        int capped = 0;
        for (int i = 0; i < state.PlayIds.Count; i++)
        {
            if (_plays.TryGetValue(state.PlayIds[i], out ActivePlay play)
                && !WorldClipMixPolicy.IsCapExemptTier(play.Tier))
                capped++;
        }

        return capped;
    }

    public bool TryFindEvictionVictim(
        int clipInstanceId,
        WorldClipMixTier incomingTier,
        float incomingDistanceMeters,
        float incomingAdjustedPriority,
        out long evictPlayId)
    {
        evictPlayId = 0;
        if (clipInstanceId == 0 || !_byClip.TryGetValue(clipInstanceId, out ClipState state))
            return false;

        long worstId = 0;
        WorldClipMixTier worstTier = WorldClipMixTier.LocalHero;
        float worstDistance = 0f;
        float worstPriority = float.MaxValue;
        bool found = false;

        for (int i = 0; i < state.PlayIds.Count; i++)
        {
            if (!_plays.TryGetValue(state.PlayIds[i], out ActivePlay play))
                continue;
            if (WorldClipMixPolicy.IsCapExemptTier(play.Tier))
                continue;

            if (!found || IsLessImportantThan(play, worstTier, worstDistance, worstPriority))
            {
                worstId = play.PlayId;
                worstTier = play.Tier;
                worstDistance = play.DistanceMeters;
                worstPriority = play.AdjustedPriority;
                found = true;
            }
        }

        if (!found)
            return false;

        if (!WorldClipMixPolicy.IncomingBeatsExisting(
                incomingTier, incomingDistanceMeters, incomingAdjustedPriority,
                worstTier, worstDistance, worstPriority))
            return false;

        evictPlayId = worstId;
        return true;
    }

    static bool IsLessImportantThan(
        in ActivePlay candidate,
        WorldClipMixTier referenceTier,
        float referenceDistance,
        float referencePriority)
    {
        if (candidate.Tier > referenceTier)
            return true;
        if (candidate.Tier < referenceTier)
            return false;
        if (candidate.DistanceMeters > referenceDistance)
            return true;
        if (candidate.DistanceMeters < referenceDistance)
            return false;
        return candidate.AdjustedPriority < referencePriority;
    }

    public long RegisterPlay(
        int clipInstanceId,
        WorldClipMixTier tier,
        float distanceMeters,
        float adjustedPriority)
    {
        if (clipInstanceId == 0)
            return 0;

        long playId = _nextPlayId++;
        var play = new ActivePlay(playId, clipInstanceId, tier, distanceMeters, adjustedPriority);
        _plays.Add(playId, play);

        if (!_byClip.TryGetValue(clipInstanceId, out ClipState state))
        {
            state = new ClipState();
            _byClip.Add(clipInstanceId, state);
        }

        state.PlayIds.Add(playId);
        return playId;
    }

    public void UnregisterPlay(long playId)
    {
        if (playId == 0 || !_plays.TryGetValue(playId, out ActivePlay play))
            return;

        _plays.Remove(playId);
        if (_byClip.TryGetValue(play.ClipInstanceId, out ClipState state))
        {
            for (int i = state.PlayIds.Count - 1; i >= 0; i--)
            {
                if (state.PlayIds[i] == playId)
                {
                    state.PlayIds.RemoveAt(i);
                    break;
                }
            }

            if (state.PlayIds.Count == 0)
                _byClip.Remove(play.ClipInstanceId);
        }
    }

    public bool TryGetPlay(long playId, out ActivePlay play) => _plays.TryGetValue(playId, out play);
}