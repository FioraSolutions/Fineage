using UnityEngine;

/// <summary>
/// Keeps a pawn's locomotion pose in step with its <em>final</em> equipment, for the local hero and for remote
/// players alike.
///
/// The original has no per-item "equip animation" event: <c>LineageWarrior.AnimateStanding()</c> asks
/// <c>GetCurWaitAnimName()</c> and passes it through <c>LoopIfNeeded(name, 1.0, 0.2)</c>, which blends only when the
/// Animator is not already in that clip. The pose is a function of the final equipment, compared against the clip
/// that is actually playing — never a cached "last animation name".
///
/// Equip notifications arrive per item, and a swap applied from one batch briefly holds the intermediate gear.
/// Posing on those notifications is what left the bare-hand clip playing with the sword parented.
/// <see cref="SyncFromPlayingClip"/> runs once at the end of an applied batch, in the same frame, when the gear is
/// final.
/// </summary>
public static class PlayerLocomotionPoseSync
{
    /// <summary>
    /// Re-pose <paramref name="entity"/> from its final gear, staying in the locomotion family its Animator is
    /// actually playing. Returns the target state name, or null when nothing was done.
    ///
    /// State, not an exception list: a pawn playing <c>sit</c>, a social gesture, a swing, a cast or a death clip has
    /// no locomotion family on the graph, so this is a no-op and those poses are left alone.
    /// </summary>
    public static string SyncFromPlayingClip(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return null;

        IAnimationController controller = ResolveController(entity);
        if (controller == null)
            return null;

        string family = PlayerLocomotionPose.PlayingFamily(CurrentClipName(controller));
        if (family == null)
            return null;

        if (!(ControllerPacketServices.Animations is BaseAnimationManager animations))
            return null;

        string equipSuffix = EquipSuffix(entity);
        if (equipSuffix == null)
            return null;

        // Same token concatenation as AnimationManager.GetFinalNameAnim (e.g. run_ + hand → run_hand).
        string animRequest = family + "_";
        string finalAnimName = animations.GetFinalNameAnim(entity.Identity.Id, animRequest);
        if (!PlayerLocomotionAnim.TryResolve(finalAnimName, out string locoStateName, out _))
            return null;

        string playingWeapon = PlayerLocomotionPose.PlayingWeaponSuffix(
            CurrentClipName(controller), family);
        if (playingWeapon != null
            && string.Equals(playingWeapon, equipSuffix, System.StringComparison.OrdinalIgnoreCase))
            return null;

        ControllerPacketServices.Animations.PlayAnimation(entity.Identity.Id, animRequest, true);
        return locoStateName;
    }

    /// <summary>
    /// The controller comes from the animation roster, where every spawned pawn is registered by
    /// <see cref="World.RegisterSpawnAnimation"/> — local hero and remote users alike. No per-type fallback here: a
    /// pawn missing from the roster must be visible as "no controller", not quietly posed through a second path.
    /// </summary>
    public static IAnimationController ResolveController(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return null;

        if (ControllerPacketServices.Animations is IAnimationManager animations)
            return animations.GetRegisteredController(entity.Identity.Id);

        return null;
    }

    /// <summary>
    /// Equip suffix of the pawn's final gear. Delegates to the one existing resolver
    /// (<see cref="BaseAnimationManager.GetEquipAnimName"/>) so the sync and every other animation path agree on the
    /// token; a second copy here would let the two drift apart.
    /// </summary>
    public static string EquipSuffix(Entity entity)
    {
        if (entity == null || entity.Identity == null)
            return null;

        if (ControllerPacketServices.Animations is BaseAnimationManager animations)
            return animations.GetEquipAnimName(entity.Identity.Id);

        return null;
    }

    /// <summary>
    /// Name of the clip the Animator plays right now. Live graph data — a cached recent name can be one transition
    /// behind, which is exactly how a stale <c>wait_Hand</c> survived an equip.
    /// </summary>
    public static string CurrentClipName(IAnimationController controller)
    {
        Animator animator = controller != null ? controller.GetAnimator() : null;
        return ClipNameFromAnimator(animator, 0);
    }

    /// <summary>
    /// Locomotion pose sync must follow the clip the Animator is blending <em>toward</em> during a weapon-swap
    /// crossfade; reading only <see cref="Animator.GetCurrentAnimatorClipInfo"/> leaves the outgoing stance stuck
    /// until the pawn moves.
    /// </summary>
    public static string ClipNameFromAnimator(Animator animator, int layerIndex = 0)
    {
        if (animator == null)
            return null;

        AnimatorClipInfo[] clips = null;
        if (animator.IsInTransition(layerIndex))
            clips = animator.GetNextAnimatorClipInfo(layerIndex);
        if (clips == null || clips.Length == 0 || clips[0].clip == null)
            clips = animator.GetCurrentAnimatorClipInfo(layerIndex);
        if (clips == null || clips.Length == 0 || clips[0].clip == null)
            return null;

        return clips[0].clip.name;
    }
}
