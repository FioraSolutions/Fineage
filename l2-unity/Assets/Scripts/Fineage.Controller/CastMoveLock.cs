/// <summary>
/// The local hero may not move, swing or click-move while a cast is in progress. That is the gameplay cast lease
/// (<see cref="CastLease"/>, server deadline or authoritative cancel) and only it: the animation hold
/// (<see cref="AnimChannel"/>) is presentation, so a hung or watchdog-cut run never keeps the hero rooted (#2226).
/// </summary>
public static class CastMoveLock
{
    public static bool IsLocked => CastLease.IsHeld;
}
