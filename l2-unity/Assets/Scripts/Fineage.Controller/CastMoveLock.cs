/// <summary>
/// The local hero may not move, swing or click-move while a cast is in progress. That is the gameplay cast lease
/// (<see cref="CastLease"/>, server deadline or authoritative cancel) of the hero and only it: the animation hold
/// (<see cref="AnimChannel"/>) is presentation, so a hung or watchdog-cut run never keeps the hero rooted, and a lease of
/// another owner (a previous session's character) never roots whoever is local now (#2226).
/// </summary>
public static class CastMoveLock
{
    public static bool IsLockedFor(int localObjectId) => CastLease.IsHeldBy(localObjectId);
}
