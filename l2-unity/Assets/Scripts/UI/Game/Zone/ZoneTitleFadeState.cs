/// <summary>
/// ZoneTitleWnd lifecycle: show at full opacity, <see cref="VisibleSeconds"/> ms (Interlude <c>TIMER_DELAY</c>), then hidden.
/// No fade — retail <c>ZoneTitleWnd.uc</c> only sets a 4000 ms UI timer before <c>HideWindow</c>.
/// </summary>
public sealed class ZoneTitleFadeState
{
    public const float VisibleSeconds = 4f;

    public bool Visible { get; private set; }
    public float Elapsed { get; private set; }

    public void Begin()
    {
        Visible = true;
        Elapsed = 0f;
    }

    public void Hide()
    {
        Visible = false;
        Elapsed = 0f;
    }

    /// <summary>Advances by <paramref name="dt"/> seconds; returns alpha 0 or 1.</summary>
    public float Advance(float dt, bool pauseClock = false)
    {
        if (!Visible)
            return 0f;
        if (!pauseClock)
            Elapsed += dt < 0f ? 0f : dt;
        if (Elapsed >= VisibleSeconds)
        {
            Hide();
            return 0f;
        }

        return 1f;
    }

    public float Alpha => Visible ? 1f : 0f;
}