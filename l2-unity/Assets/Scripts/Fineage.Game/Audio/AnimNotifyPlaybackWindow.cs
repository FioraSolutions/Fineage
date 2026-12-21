/// <summary>
/// Decides which slice of a normalized anim sequence may fire notifies this step.
/// Every forward advance of the same clip is playback, whatever its speed: attack states run at patkspd and
/// locomotion at run_speed / walk_speed, so a frame may cover more than the authored rate (#2453, #2455). The notifies
/// crossed in that advance fire on this frame (a span wider than one authored frame keeps only the latest sound,
/// swing cues always fire). A normalized jump wider than wall-clock time allows at the fastest gameplay cycle is a pose
/// discontinuity and does not replay notifies (#1771). Only a mid-cycle join without history skips notifies that already passed.
/// A span wider than one authored frame keeps only the latest sound notify.
/// </summary>
public static class AnimNotifyPlaybackWindow
{
    /// <summary>
    /// Shortest real-time normalized cycle Fineage still treats as continuous playback (patkspd, run_speed). Wall-clock
    /// budget uses this instead of the authored sequence length so a compressed swing is not mistaken for a seek.
    /// </summary>
    const float MinPlaybackCycleSeconds = 0.25f;

    public struct Result
    {
        public float Cursor;
        public bool Emit;
        public bool Wrapped;
        public float FromExclusive;
        public float ToInclusive;
        public float Span;
        public float OneFrame;
        public string Error;
    }

    /// <summary>
    /// Position inside the authored sequence for a state at <paramref name="normalized"/> normalized time. A looping
    /// state wraps; a one-shot state (Loop Time off: death, rebirth, swings) holds its last frame while the Animator
    /// keeps counting, so it clamps at 1 instead of wrapping and replaying every notify once per clip length.
    /// </summary>
    public static float Cycle(float normalized, bool loop) =>
        loop ? normalized - (float)System.Math.Floor(normalized) : System.Math.Min(normalized, 1f);

    public static Result Step(
        bool hasLast,
        float lastNormalized,
        float cycle,
        float deltaSeconds,
        float rate,
        int frameCount,
        bool freshOneShot = false)
    {
        Result result = new Result
        {
            Cursor = cycle,
            OneFrame = frameCount > 0 ? 1f / frameCount : float.NaN
        };

        if (rate <= 0f || frameCount <= 0)
        {
            result.Error = "AnimNotifyPlayback: sequence is missing rate or frameCount, notify catch-up skipped rate="
                + rate.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " frames=" + frameCount;
            return result;
        }

        if (deltaSeconds < 0f)
            deltaSeconds = 0f;

        if (!hasLast && freshOneShot)
        {
            // [agent 1] A one-shot clip (death, swing: Loop Time off) that was just started plays from its first frame, so
            // every notify up to the first sample belongs to it, however late that sample is (a hitch, or a crossfade
            // that put the first observation past the first authored frame). Mid-cycle joins of a clip that has been
            // playing for a while are not this case. Span 0: nothing here is a catch-up that keeps only the latest.
            result.Emit = true;
            result.FromExclusive = -0.0001f;
            result.ToInclusive = cycle;
            result.Span = 0f;
            return result;
        }

        if (!hasLast)
        {
            // The first sample is rarely exactly 0. A start-of-clip notify (the death
            // cry sits a fraction of a frame in) still belongs to this observation when
            // it lands inside the first authored frame. Joining mid-cycle does not
            // replay notifies that already passed.
            if (cycle <= result.OneFrame + 0.0001f)
            {
                result.Emit = true;
                result.FromExclusive = -0.0001f;
                result.ToInclusive = cycle;
                result.Span = cycle + 0.0001f;
            }
            return result;
        }

        bool wrapped = cycle + 0.0001f < lastNormalized;
        float span = wrapped ? (1f - lastNormalized) + cycle : cycle - lastNormalized;
        if (span < 0f)
            span = 0f;
        // Wall-clock frame time bounds how much normalized time can advance in one step. Authored rate is wrong here:
        // patkspd/run_speed compress the real cycle below frameCount/rate. A tiny delta with a huge span is a pose
        // discontinuity (#1771); the same span after a long frame is legitimate catch-up.
        float maxAdvance = deltaSeconds / MinPlaybackCycleSeconds + result.OneFrame;
        result.Span = span;
        result.Wrapped = wrapped;
        result.FromExclusive = lastNormalized;
        result.ToInclusive = cycle;
        result.Emit = span <= maxAdvance;
        return result;
    }

    public static bool ShouldPlayOnlyLatest(float span, float oneFrame) =>
        oneFrame > 0f && span > oneFrame;

    /// <summary>
    /// Tie-breaker when <see cref="ShouldPlayOnlyLatest"/> collapses multiple sound notifies in one frame.
    /// Strictly later notifies still win, but at the same timestamp a guaranteed surface footstep
    /// (<c>SurfaceStep == true</c>, <c>Random == 100</c>) is never overwritten by a co-timed low-chance
    /// breath notify (<c>Random == 5</c>), which otherwise drops Footstep #1 95% of the time (#2527).
    /// </summary>
    public static bool ShouldReplaceChosenSound(
        bool hasChosen,
        float candidateKey,
        bool candidateSurfaceStep,
        int candidateRandom,
        float chosenKey,
        bool chosenSurfaceStep,
        int chosenRandom)
    {
        if (!hasChosen)
            return true;
        if (candidateKey > chosenKey + 0.0001f)
            return true;
        if (candidateKey + 0.0001f < chosenKey)
            return false;
        if (candidateSurfaceStep != chosenSurfaceStep)
            return candidateSurfaceStep;
        return candidateRandom > chosenRandom;
    }
}
