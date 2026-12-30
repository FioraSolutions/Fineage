/// <summary>
/// Tracks the hero's current Interlude zone id and which zone id last received an on-screen title.
/// <see cref="Reset"/> clears both (login / world rebind). When region titles are disabled, the current
/// zone is synced as "already presented" so re-enabling the option does not flash a stale name.
/// </summary>
public sealed class ZoneTitleTransitionTracker
{
    int _currentZoneId = -1;
    int _lastPresentedZoneId = -1;

    public int CurrentZoneId => _currentZoneId;
    public int LastPresentedZoneId => _lastPresentedZoneId;

    public void Reset()
    {
        _currentZoneId = -1;
        _lastPresentedZoneId = -1;
    }

    /// <summary>
    /// Call on every resolved zone sample. Sets <paramref name="tryPresent"/> when a title should be
    /// attempted (region titles on and this zone id has not been presented yet).
    /// </summary>
    public void OnSample(int zoneId, bool showRegionTitles, out bool tryPresent)
    {
        _currentZoneId = zoneId;
        if (!showRegionTitles)
        {
            _lastPresentedZoneId = zoneId;
            tryPresent = false;
            return;
        }

        tryPresent = zoneId != _lastPresentedZoneId;
    }

    public void MarkPresented(int zoneId) => _lastPresentedZoneId = zoneId;
}