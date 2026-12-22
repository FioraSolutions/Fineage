/// <summary>
/// One zone change → one title. Same zone id never re-triggers (teleport within the zone, per-frame samples);
/// <see cref="Reset"/> (login / world rebind) makes the next zone show again.
/// </summary>
public sealed class ZoneTitleTransitionTracker
{
    int _lastZoneId = -1;

    public int LastZoneId => _lastZoneId;

    /// <summary>True when <paramref name="zoneId"/> differs from the last shown zone.</summary>
    public bool Enter(int zoneId)
    {
        if (zoneId == _lastZoneId)
            return false;
        _lastZoneId = zoneId;
        return true;
    }

    public void Reset() => _lastZoneId = -1;
}
