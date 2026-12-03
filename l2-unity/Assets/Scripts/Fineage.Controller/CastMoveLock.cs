using UnityEngine;

/// <summary>
/// Local player is rooted for the whole cast, not just up to <c>HitTime</c>: Mobius never lets a caster walk during
/// the cast, and Interlude's cast clip keeps playing its aftercast/recoil frames well past HitTime. Ending the lock on
/// the timer alone let movement input take over while the animator was still in the cast pose, so the hero glided
/// across the ground in a casting pose (Aura Flare and every magic skill with a recovery clip).
///
/// The lock therefore lasts until the cast <see cref="AnimChannel"/> is released, which happens when the state machine
/// leaves the cast state or the client finishes the cast clip — the same single point that ends the cast presentation.
/// </summary>
public static class CastMoveLock
{
    static float _until;

    public static bool IsLocked => Time.unscaledTime < _until || AnimChannel.IsHeld(AnimChannel.Kind.Cast);

    public static void Begin(int hitTimeMs)
    {
        if (hitTimeMs <= 0)
            return;
        _until = Mathf.Max(_until, Time.unscaledTime + hitTimeMs / 1000f);
    }

    public static void Clear() => _until = 0f;
}
