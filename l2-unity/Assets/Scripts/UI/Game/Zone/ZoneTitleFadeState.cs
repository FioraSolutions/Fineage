/// <summary>
/// ZoneTitleWnd lifecycle: fade-in → hold (Interlude <c>TIMER_DELAY = 4000</c> ms) → fade-out → hidden.
/// </summary>
public sealed class ZoneTitleFadeState
{
    public const float FadeInSeconds = 0.5f;
    public const float HoldSeconds = 4f;
    public const float FadeOutSeconds = 1f;

    public ZoneTitlePhase Current { get; private set; } = ZoneTitlePhase.Hidden;
    public float Elapsed { get; private set; }
    public bool Visible => Current != ZoneTitlePhase.Hidden;

    public void Begin()
    {
        Current = ZoneTitlePhase.FadeIn;
        Elapsed = 0f;
    }

    public void Hide()
    {
        Current = ZoneTitlePhase.Hidden;
        Elapsed = 0f;
    }

    /// <summary>Advances by <paramref name="dt"/> seconds; returns current alpha 0..1.</summary>
    public float Advance(float dt, bool pauseClock = false)
    {
        if (Current == ZoneTitlePhase.Hidden)
            return 0f;
        if (!pauseClock)
            Elapsed += dt < 0f ? 0f : dt;
        while (Current != ZoneTitlePhase.Hidden && Elapsed >= Duration(Current))
        {
            Elapsed -= Duration(Current);
            Current = Current == ZoneTitlePhase.FadeIn ? ZoneTitlePhase.Hold : Current == ZoneTitlePhase.Hold ? ZoneTitlePhase.FadeOut : ZoneTitlePhase.Hidden;
        }

        return Alpha;
    }

    public float Alpha
    {
        get
        {
            switch (Current)
            {
                case ZoneTitlePhase.FadeIn: return Clamp01(Elapsed / FadeInSeconds);
                case ZoneTitlePhase.Hold: return 1f;
                case ZoneTitlePhase.FadeOut: return 1f - Clamp01(Elapsed / FadeOutSeconds);
                default: return 0f;
            }
        }
    }

    static float Duration(ZoneTitlePhase p) =>
        p == ZoneTitlePhase.FadeIn ? FadeInSeconds : p == ZoneTitlePhase.Hold ? HoldSeconds : FadeOutSeconds;

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}

public enum ZoneTitlePhase
{
    Hidden,
    FadeIn,
    Hold,
    FadeOut,
}
