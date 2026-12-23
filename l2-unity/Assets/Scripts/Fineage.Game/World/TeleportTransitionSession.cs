using UnityEngine;

public enum TeleportTransitionPhase
{
    Idle,
    FadeOut,
    Hold,
    FadeIn,
}

/// <summary>
/// Deterministic teleport screen transition: fade-out while destination loads, instant snap, fade-in.
/// Advance with fixed dt in EditMode tests (no coroutines).
/// </summary>
public sealed class TeleportTransitionSession
{
    public const float FadeOutSeconds = 0.35f;
    public const float FadeInSeconds = 0.35f;
    public const float MaxWaitReadySeconds = 8f;
    /// <summary>Planar L2 UU — below this with tiles ready skips the fade.</summary>
    public const float NearTeleportPlanarL2Uu = 600f;

    public TeleportTransitionPhase Phase { get; private set; } = TeleportTransitionPhase.Idle;
    public float PhaseElapsed { get; private set; }
    public float WaitReadyElapsed { get; private set; }
    public Vector3 DestinationUnity { get; private set; }
    public bool UsesOverlay { get; private set; }
    public bool Snapped { get; private set; }

    public bool Active => Phase != TeleportTransitionPhase.Idle;
    public bool HoldingStreamingFocal => Phase != TeleportTransitionPhase.Idle;

    public float OverlayAlpha
    {
        get
        {
            switch (Phase)
            {
                case TeleportTransitionPhase.FadeOut:
                    return Clamp01(PhaseElapsed / FadeOutSeconds);
                case TeleportTransitionPhase.Hold:
                    return 1f;
                case TeleportTransitionPhase.FadeIn:
                    return 1f - Clamp01(PhaseElapsed / FadeInSeconds);
                default:
                    return 0f;
            }
        }
    }

    public bool ShouldSnapNow() => !Snapped && Phase == TeleportTransitionPhase.Hold;

    public bool ShouldBeginFadeIn(bool destinationReady)
    {
        if (Phase != TeleportTransitionPhase.Hold || !Snapped)
            return false;
        if (destinationReady)
            return true;
        return WaitReadyElapsed >= MaxWaitReadySeconds;
    }

    public static bool ShouldUseOverlay(bool destinationTilesReady, float planarDistanceL2Uu) =>
        !destinationTilesReady || planarDistanceL2Uu >= NearTeleportPlanarL2Uu;

    public void Begin(Vector3 destinationUnity, bool destinationTilesReady, float planarDistanceL2Uu)
    {
        DestinationUnity = destinationUnity;
        UsesOverlay = ShouldUseOverlay(destinationTilesReady, planarDistanceL2Uu);
        PhaseElapsed = 0f;
        WaitReadyElapsed = 0f;
        Snapped = false;

        if (!UsesOverlay)
        {
            Phase = TeleportTransitionPhase.Hold;
            return;
        }

        Phase = TeleportTransitionPhase.FadeOut;
    }

    public void MarkSnapped() => Snapped = true;

    public void Advance(float dt, bool destinationReady)
    {
        if (Phase == TeleportTransitionPhase.Idle)
            return;

        if (dt < 0f)
            dt = 0f;

        if (Phase == TeleportTransitionPhase.FadeOut)
        {
            PhaseElapsed += dt;
            if (PhaseElapsed >= FadeOutSeconds)
            {
                PhaseElapsed -= FadeOutSeconds;
                Phase = TeleportTransitionPhase.Hold;
                PhaseElapsed = 0f;
            }
        }
        else if (Phase == TeleportTransitionPhase.Hold)
        {
            if (Snapped)
                WaitReadyElapsed += dt;

            if (!UsesOverlay && Snapped)
            {
                ForceComplete();
                return;
            }

            if (ShouldBeginFadeIn(destinationReady))
            {
                Phase = TeleportTransitionPhase.FadeIn;
                PhaseElapsed = 0f;
            }
        }
        else if (Phase == TeleportTransitionPhase.FadeIn)
        {
            PhaseElapsed += dt;
            if (PhaseElapsed >= FadeInSeconds)
            {
                Phase = TeleportTransitionPhase.Idle;
                PhaseElapsed = 0f;
                WaitReadyElapsed = 0f;
                Snapped = false;
            }
        }
    }

    public void ForceComplete()
    {
        Phase = TeleportTransitionPhase.Idle;
        PhaseElapsed = 0f;
        WaitReadyElapsed = 0f;
        Snapped = false;
    }

    static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
}