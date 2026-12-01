using UnityEngine;

/// <summary>
/// What the shared locomotion pipeline (<c>AnimationManager.PlayAnimation</c> -> <see cref="LocomotionRates"/> ->
/// <see cref="PlayerLocomotionPlayback"/>) needs from whoever walks: a world <see cref="Entity"/> (speeds from the
/// server template in Stats) or the char-select pawn (speeds from the official sequence). The animation registry is
/// keyed by object id and holds exactly this contract, never a null.
/// </summary>
public interface ILocomotionActor
{
    int LocomotionObjectId { get; }

    /// <summary>Race/sex/owner mesh the clip resolver and the sequence clock read.</summary>
    PlayerLocomotionPlayback.Subject LocomotionSubject { get; }

    /// <summary>The controller whose run_speed / walk_speed floats are driven.</summary>
    IAnimationController LocomotionController { get; }

    /// <summary>Weapon token of the locomotion state names (wait_/walk_/run_ + token).</summary>
    string LocomotionWeaponToken { get; }

    /// <summary>Npc_Basic / Monster_Basic use bare run/walk state names.</summary>
    bool UsesNpcLocomotionClipNames { get; }

    /// <summary>
    /// current / authored planar speed (meters per second) for the gait whose clip is <paramref name="clipName"/>.
    /// Authored is the pawn GroundSpeed the sequence plays at rate 1. Returns false when the data is missing
    /// (the implementer has already logged what is missing).
    /// </summary>
    bool TryResolveSpeeds(bool walk, Animator animator, string clipName, out float currentMetersPerSecond, out float authoredMetersPerSecond);
}
