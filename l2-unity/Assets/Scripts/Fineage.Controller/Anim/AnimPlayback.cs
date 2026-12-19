using UnityEngine;

/// <summary>
/// Playback-rate channels for character animators. Keep them orthogonal:
/// <list type="bullet">
/// <item><b>Locomotion</b> — Animator floats <c>run_speed</c> / <c>walk_speed</c>
/// (<see cref="LocomotionGait"/>).</item>
/// <item><b>Combat</b> — Animator float <c>patkspd</c> and <see cref="CastClipPlayable"/> phase speeds.</item>
/// <item><b>Gesture</b> — fixed <see cref="GestureRate"/> (pickup, death, rebirth, lobby social).
/// Gesture AnimatorStates must not use locomotion/combat speed parameters.</item>
/// </list>
/// </summary>
public static class AnimPlayback
{
    public const float GestureRate = 1f;

    /// <summary>
    /// THE one restore of a pawn's root Animator.speed to the authored rate (#2226 5b S6): the run's exit
    /// (<c>IAnimationManager.RestoreAnimatorSpeed</c>), a gesture, a pose/locomotion/attack/death entry and a spawn all
    /// reset the speed through here — no second writer of "speed back to 1". Cast phase speeds are not animator speed:
    /// they are the plan's playable speeds (<c>CastPhaseTimingMath</c>).
    /// </summary>
    public static void RestoreAnimatorSpeed(IAnimationController controller)
    {
        if (controller == null)
            throw new System.ArgumentNullException(nameof(controller), "[AnimPlayback] restore of the animator speed needs the pawn's controller");
        controller.SetAnimatorSpeed(GestureRate);
    }

    /// <summary>
    /// THE one write of a root <see cref="Animator.speed"/> (#2226 5b S6): the controller's SetAnimatorSpeed, every state
    /// machine behaviour (cast / SpAtk / monster damage and death), petrify, pool reuse and spawn init set the speed
    /// through here. A direct <c>animator.speed =</c> anywhere else fails AnimatorSpeedSingleWriterEditModeTests.
    /// </summary>
    public static void SetAnimatorSpeed(Animator animator, float speed)
    {
        if (animator == null)
            throw new System.ArgumentNullException(nameof(animator), "[AnimPlayback] set of the animator speed needs the Animator");
        animator.speed = speed;
    }

    /// <summary>Back to the authored rate (<see cref="GestureRate"/>) on a bare Animator; the controller-level restore is the overload above.</summary>
    public static void RestoreAnimatorSpeed(Animator animator)
    {
        SetAnimatorSpeed(animator, GestureRate);
    }

    /// <summary>
    /// Rate that plays an imported clip at its retail wall-clock length. L2 sequences are
    /// authored at 30 fps (AnimTween col "rate") but the imported clips keep the same keys on a
    /// 24 fps timeline, so the timeline is 25% longer and has to be scrubbed faster
    /// (46-frame SpAtk06 = 45/24 s in Unity, 45/30 s in the client).
    /// Use for animation that is not driven by combat speed, e.g. buff gestures.
    /// </summary>
    public const float AuthoredRate = 30f / 24f;

    /// <summary>
    /// Interlude PicItem is a short authored gesture (~4 frames @ 24fps ≈ 0.17s for MMagic).
    /// Not tied to server HitTime / PAtk — play at clip length, do not stretch.
    /// </summary>
    public const float PickupFallbackSeconds = 0.2f;

    /// <summary>
    /// Clear root Animator.speed and attack multiplier so a gesture plays at authored timing.
    /// Does not touch run_speed/walk_speed — gait stays ready when locomotion resumes.
    /// </summary>
    public static void PrepareGesture(IAnimationController controller)
    {
        if (controller == null)
            return;
        RestoreAnimatorSpeed(controller);
        controller.SetPAtkSpeed(GestureRate);
    }

    /// <summary>Posture transitions (sit / stand / chair*) use ukx sequence rate, not gesture default 1.</summary>
    public static bool IsPostureAnimatorState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        return string.Equals(stateName, "sit", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "stand", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "sitwait", System.StringComparison.OrdinalIgnoreCase)
            || stateName.IndexOf("ChairSit", System.StringComparison.OrdinalIgnoreCase) >= 0
            || stateName.IndexOf("ChairStand", System.StringComparison.OrdinalIgnoreCase) >= 0
            || stateName.IndexOf("ChairWait", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Full-body social / idle fidget states that must not play over walk/run
    /// (Interlude: SocialAction and local SpWait only while standing still).
    /// </summary>
    public static bool IsFullBodySocialAnimatorState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        return string.Equals(stateName, InterludeSocialAnimationCatalog.SocialAnimatorStateName,
                   System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "social", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "spwait", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "spwait01", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "spwait02", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Clip currently playing is a full-body social/SpWait sequence (not locomotion).</summary>
    public static bool IsFullBodySocialClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        if (clipName.IndexOf("Social_", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf("spwait", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf(".ao_social", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    public static bool IsAnimatorInFullBodySocial(Animator animator, int layer = 0)
    {
        if (animator == null)
            return false;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
        if (StateIsFullBodySocial(current))
            return true;

        if (!animator.IsInTransition(layer))
            return false;

        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
        return StateIsFullBodySocial(next);
    }

    static bool StateIsFullBodySocial(AnimatorStateInfo stateInfo)
    {
        if (stateInfo.fullPathHash == 0)
            return false;
        if (stateInfo.IsName(InterludeSocialAnimationCatalog.SocialAnimatorStateName))
            return true;
        if (stateInfo.IsName("social"))
            return true;
        if (stateInfo.IsName("spwait") || stateInfo.IsName("spwait01") || stateInfo.IsName("spwait02"))
            return true;
        return false;
    }

    /// <summary>
    /// Animator.speed so a Unity clip matches retail wall-clock (frameCount / sequence rate from anim-notifies).
    /// </summary>
    public static float PostureAnimatorRate(float unityClipLength, float officialWallClockSeconds)
    {
        if (unityClipLength < 0.01f || officialWallClockSeconds <= 0.001f)
            return GestureRate;
        return Mathf.Clamp(unityClipLength / officialWallClockSeconds, 0.05f, 4f);
    }

    /// <summary>Authored PicItem length (no time-stretch). Used for gait resume wait.</summary>
    public static float PickupPlaySeconds(float clipLength)
    {
        return clipLength > 0.01f ? clipLength : PickupFallbackSeconds;
    }
}
