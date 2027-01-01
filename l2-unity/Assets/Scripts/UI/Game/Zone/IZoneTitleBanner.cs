/// <summary>Interlude zone title presentation (ZoneTitleWnd).</summary>
public interface IZoneTitleBanner
{
    void BindHud(IGameHudUi hud);

    /// <summary>Queues the latest zone name; starts presentation when HUD and loading overlay allow.</summary>
    void QueuePresentation(string zoneName);

    /// <summary>True after <see cref="ZoneTitleFadeState"/> has begun for a queued title (not merely pending).</summary>
    bool IsPresentationActive { get; }

    /// <summary>The zone name currently shown or pending presentation.</summary>
    string ActiveZoneNameForTest { get; }

    /// <summary>Flush pending UI and advance fade (call after <see cref="QueuePresentation"/> in tests).</summary>
    void Pump(float unscaledDeltaTime);

    /// <summary>
    /// Returns true once per on-screen <c>PresentZoneName</c> (consumed). Pending-only queues while blocked do not set it.
    /// </summary>
    bool ConsumePresentationCommitted();
}