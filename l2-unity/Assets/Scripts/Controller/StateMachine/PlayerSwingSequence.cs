using UnityEngine;

/// <summary>
/// Counts local basic-attack swings the server has ordered (one <see cref="Begin"/> per rx.attack that starts the swing
/// animation). A swing animation state ends itself on wall-clock (server cycle) from OnStateUpdate; when the server's next
/// swing arrives a few ms before that, the OLD state is still updating while the new swing's state is entered, and its
/// end-of-cycle SwitchToIdle used to cancel the NEW swing (intention IDLE + WAIT_RETURN one frame after anim.start).
/// A state remembers the sequence it was entered under and must not idle the player once a newer swing began.
/// </summary>
public static class PlayerSwingSequence
{
    /// <summary>How long a newer swing may take to enter its animation state before the old state idles anyway.</summary>
    const float EnterGraceSec = 0.5f;

    static float _lastBeginTime = float.NegativeInfinity;

    public static int Current { get; private set; }

    static float _swingEndUnscaled = float.NegativeInfinity;

    /// <summary>
    /// The local swing the server ordered is still running (Mobius <c>isAttackingNow</c>). A move click in this window is
    /// sent to the server, which saves it and replays it at the swing end; the pawn must not start running meanwhile.
    /// </summary>
    public static bool IsSwinging => Time.unscaledTime < _swingEndUnscaled;

    public static void Begin(float cycleMs)
    {
        Current++;
        _lastBeginTime = Time.time;
        _swingEndUnscaled = Time.unscaledTime + Mathf.Max(0f, cycleMs) / 1000f;
    }

    /// <summary>
    /// True when a swing newer than <paramref name="enteredUnder"/> was ordered within the last <see cref="EnterGraceSec"/>.
    /// The grace keeps a swing whose state never entered from leaving the pawn stuck in ATTACKING.
    /// </summary>
    public static bool IsSuperseded(int enteredUnder) =>
        enteredUnder != Current && Time.time - _lastBeginTime < EnterGraceSec;
}
