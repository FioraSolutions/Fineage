using System.Collections.Generic;

/// <summary>Tracks per-clip concurrency and burst windows for <see cref="WorldClipMixPolicy"/> (#3096).</summary>
public sealed class WorldClipMixLedger
{
    sealed class ClipState
    {
        public int ActiveCount;
        public readonly List<float> BurstStarts = new List<float>(8);
    }

    readonly Dictionary<int, ClipState> _byClip = new Dictionary<int, ClipState>(64);

    public int ActiveCountForClip(int clipInstanceId)
    {
        if (clipInstanceId == 0)
            return 0;
        return _byClip.TryGetValue(clipInstanceId, out ClipState state) ? state.ActiveCount : 0;
    }

    public int BurstStartsInWindow(int clipInstanceId, float timeUnscaled)
    {
        if (clipInstanceId == 0 || !_byClip.TryGetValue(clipInstanceId, out ClipState state))
            return 0;

        float windowStart = timeUnscaled - WorldClipMixPolicy.BurstWindowSeconds;
        int count = 0;
        for (int i = 0; i < state.BurstStarts.Count; i++)
        {
            if (state.BurstStarts[i] >= windowStart)
                count++;
        }

        return count;
    }

    public void RegisterPlay(int clipInstanceId, float timeUnscaled)
    {
        if (clipInstanceId == 0)
            return;

        if (!_byClip.TryGetValue(clipInstanceId, out ClipState state))
        {
            state = new ClipState();
            _byClip.Add(clipInstanceId, state);
        }

        state.ActiveCount++;
        state.BurstStarts.Add(timeUnscaled);
        PruneBurst(state, timeUnscaled);
    }

    public void UnregisterPlay(int clipInstanceId, float timeUnscaled)
    {
        if (clipInstanceId == 0 || !_byClip.TryGetValue(clipInstanceId, out ClipState state))
            return;

        if (state.ActiveCount > 0)
            state.ActiveCount--;
        PruneBurst(state, timeUnscaled);

        if (state.ActiveCount <= 0 && state.BurstStarts.Count == 0)
            _byClip.Remove(clipInstanceId);
    }

    static void PruneBurst(ClipState state, float timeUnscaled)
    {
        float windowStart = timeUnscaled - WorldClipMixPolicy.BurstWindowSeconds;
        int write = 0;
        for (int read = 0; read < state.BurstStarts.Count; read++)
        {
            float t = state.BurstStarts[read];
            if (t >= windowStart)
            {
                if (write != read)
                    state.BurstStarts[write] = t;
                write++;
            }
        }

        if (write < state.BurstStarts.Count)
            state.BurstStarts.RemoveRange(write, state.BurstStarts.Count - write);
    }
}