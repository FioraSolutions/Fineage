using UnityEngine;

/// <summary>
/// The one place run_speed / walk_speed are computed and written, for every <see cref="ILocomotionActor"/>:
/// rate = (current / authored) * clipLength / officialCycle via <see cref="PlayerLocomotionPlayback"/>.
/// </summary>
public static class LocomotionRates
{
    public static void Refresh(ILocomotionActor actor)
    {
        if (actor == null)
            throw new System.ArgumentNullException(nameof(actor), "[LocomotionRates] no actor — the locomotion rates were not refreshed.");

        if (actor is Entity entity && entity.Stats != null)
            PawnMoveSpeed.EnsureAuthoredTemplateFromLive(entity.Stats);

        IAnimationController animation = actor.LocomotionController;
        if (animation == null)
            return;

        Animator animator = animation.GetAnimator();
        bool inWater = actor is Entity entity && entity.Identity != null && entity.Identity.InWater;
        string suffix = actor.LocomotionWeaponToken;
        string runClip = inWater
            ? PlayerSwimAnim.SwimMove
            : actor.UsesNpcLocomotionClipNames
                ? AnimationNames.MONSTER_RUN.Value
                : AnimationNames.RUN.Concat(suffix);
        string walkClip = inWater
            ? PlayerSwimAnim.SwimMove
            : actor.UsesNpcLocomotionClipNames
                ? AnimationNames.MONSTER_WALK.Value
                : AnimationNames.WALK.Concat(suffix);

        PlayerLocomotionPlayback.Subject subject = actor.LocomotionSubject;
        float runRate = Rate(actor, subject, animator, runClip, walk: false);
        float walkRate = Rate(actor, subject, animator, walkClip, walk: true);
        if (animation is BaseAnimationController baseAnimation)
        {
            baseAnimation.SetRunSpeed(runRate);
            baseAnimation.SetWalkSpeed(walkRate);
        }
    }

    static float Rate(ILocomotionActor actor, PlayerLocomotionPlayback.Subject subject, Animator animator, string clip, bool walk)
    {
        // A missing speed is passed as 0: ResolveOne then logs "missing GroundSpeed" with race/sex/clip and returns 0.
        if (!actor.TryResolveSpeeds(walk, animator, clip, out float current, out float authored))
            authored = 0f;
        return walk
            ? PlayerLocomotionPlayback.ResolveWalkRate(subject, animator, clip, current, authored)
            : PlayerLocomotionPlayback.ResolveRunRate(subject, animator, clip, current, authored);
    }
}
