
using UnityEngine;

public static partial class EntityActionVisual
{
    public static void PlayCombatWait(Entity entity, float? fadeDuration = null)
    {
        UserEntity userWait = entity as UserEntity;
        if (userWait != null && userWait.IsAttackVisualPlaying())
            return;

        if (entity is UserEntity user)
        {
            MagicGaitTrace.Event(entity, "PlayCombatWait", "→atkwait");
            PlayUserLocomotion(user, "atkwait", fadeDuration);
            return;
        }

        if (!CanPlayAnim(entity))
            return;

        TryPlayCreatureAnim(entity, MonsterAnim.AtkWait);
    }

    public static void PlaySocial(Entity entity, int actionId)
    {
        if (entity == null)
            return;

        if (InterludePacketPresentationCatalog.TryResolveSocialAction(
                actionId, out InterludePresentationKind socialKind))
        {
            LevelUpCelebrationPresentation.TryPlay(
                entity, socialKind, "SocialAction actionId=" + actionId);
        }

        // Cast owns this pawn's Animator while its own AnimChannel.Cast is held (per pawn, #2226 5b S5).
        if (entity.Identity == null)
            throw new System.InvalidOperationException("[SocialAnim] action id=" + actionId + " on entity=" + entity.name + " without an identity");
        if (!AnimChannel.CanPlay(AnimChannel.Kind.Social, entity.Identity.Id))
        {
            Debug.LogError(
                "[SocialAnim] action id=" + actionId + " blocked: AnimChannel.Cast is active on entity=" +
                entity.name);
            return;
        }

        string socialState = InterludeSocialAnimationCatalog.SocialAnimatorStateName;
        if (entity is PlayerEntity || entity is UserEntity)
        {
            if (!PlayerSocialAnimApply.TryPrepareSocialClip(entity, actionId, out socialState))
                return;
        }

        // One shared path for EVERY pawn — hero, remote player, NPC, monster: resolve the
        // roster-registered IAnimationController through the single shared resolver
        // (PlayerSocialAnimApply.ResolveController, also used to fetch the Animator above)
        // and CrossFade through it. No root-NetworkAnimationController fallback, no isLocal
        // branch. Mobius sends SocialAction to creatures too — Npc.onRandomAnimation
        // (Npc.java:241-251) → Creature.broadcastSocialAction (Creature.java:626-640) — and
        // before this unification those pawns reached the same controller via the root NAC
        // or TryPlayExactAnimatorState/TryPlayCreatureAnim, i.e. the same registered
        // controller; the unified roster path preserves that result. A pawn with no
        // registered controller is a loud error naming the action id (in the resolver).
        IAnimationController controller = PlayerSocialAnimApply.ResolveController(entity, actionId);
        if (controller == null)
            return;

        Animator animator = controller.GetAnimator();
        if (animator == null)
        {
            Debug.LogError(
                "[SocialAnim] action id=" + actionId + " entity=" + entity.name +
                " missing Animator on animation controller " + controller.GetType().Name);
            return;
        }

        int stateHash = Animator.StringToHash(socialState);
        if (!animator.HasState(0, stateHash))
        {
            Debug.LogError(
                "[SocialAnim] action id=" + actionId + " entity=" + entity.name +
                " animator state missing name=" + socialState +
                " controller=" + (animator.runtimeAnimatorController != null
                    ? animator.runtimeAnimatorController.name
                    : "(null)"));
            return;
        }

        AnimPlayback.PrepareGesture(controller);
        controller.CrossFadeInFixedTime(socialState, LocomotionCrossFadeSettings.FixedDuration);
    }

    public static void PlayWaitType(Entity entity, WaitType waitType)
    {
        if (entity == null)
            return;

        // The local hero is a PlayerEntity, not a UserEntity: it drives its own Player_Basic controller,
        // and it also receives these packets (the zone includes the actor in every wait-type fan-out).
        if (waitType == WaitType.WT_SITTING || waitType == WaitType.WT_STANDING)
        {
            PlaySitStand(entity, waitType);
            return;
        }

        if (waitType == WaitType.WT_START_FAKEDEATH)
        {
            // WaitType 2 is not bDead: the pawn plays the death clip but keeps HP/MP (Mobius _isFakeDeath).
            PlayFakeDeathPose(entity);
            return;
        }

        if (waitType == WaitType.WT_STOP_FAKEDEATH)
        {
            // Mobius stopFakeDeath broadcasts the wait type and then Revive. The rebirth clip for the local hero
            // comes from the Revive packet (state machine → REBIRTH → "rebirth"), so here only the latch is released.
            if (entity is PlayerEntity)
            {
                ClearFakeDeathPose(entity);
                return;
            }
            PlayRevive(entity);
            return;
        }

        if (entity is UserEntity userStop)
            PlayUserLocomotion(userStop, "wait");
    }

    /// <summary>
    /// <c>ChangeWaitType</c> sitting/standing. Player_Basic carries <c>sit</c> (Sit clip, then the looping
    /// <c>sit_wait</c>) and <c>stand</c>; every race override controller swaps in its own clips.
    /// </summary>
    static void PlaySitStand(Entity entity, WaitType waitType)
    {
        if (entity.Identity == null)
            return;

        // One posture store for hero and remotes: logical posture from the zone, visual transition + generation.
        PostureTracker.ApplyServer(entity.Identity.Id, waitType == WaitType.WT_SITTING);

        if (waitType == WaitType.WT_SITTING)
        {
            // Sitting ends this entity's own cast only: a remote player sitting must not drop the
            // local cast channel (the slot is global; the cancel is owner-scoped).
            MagicSkillPresentation.CancelCastChannel(entity.Identity.Id, "sit");
            PlaySitClip(entity);
            return;
        }

        // Standing back up: Player_Basic / race override carry "stand". The seat pose stays held until the stand
        // clip ends (PlayerStateStand → EntityActionMachine.CompletePostureTransition), so no wait CrossFade cuts it.
        if ((entity is PlayerEntity || entity is UserEntity)
            && entity.Identity != null
            && TryPlayPostureAnimatorState(entity, "stand"))
            return;

        if (entity.Identity != null && ControllerPacketServices.Animations != null)
            ControllerPacketServices.Animations.PlayAnimation(
                entity.Identity.Id, AnimationNames.WAIT.ToString(), true);
    }

    /// <summary>
    /// The hero CrossFades the Player_Basic <c>sit</c> state through AnimationManager (no bool graph drives it);
    /// everyone else CrossFades the same state on their override controller.
    /// </summary>
    static void PlaySitClip(Entity entity)
    {
        NetworkAnimationController nac = entity.GetAnimatorController();
        if (nac == null)
            return;
        // Same entry as the hero: PlayExactAnimatorState prepares the gesture and applies the retail sit rate
        // (#2423). PlayerStatePostureRate keeps the rate per posture state afterwards.
        if (entity.Identity != null && TryPlayPostureAnimatorState(entity, "sit"))
            return;

        Animator animator = nac.GetAnimator();
        if (animator == null || !animator.HasState(0, Animator.StringToHash("sit")))
        {
            Debug.LogError(
                "[ChangeWaitType] sit animation missing objectId="
                + (entity.Identity != null ? entity.Identity.Id.ToString() : "?")
                + " race=" + entity.RaceId
                + " animator=" + (animator != null ? animator.name : "(null)")
                + " state=sit (no AnimationManager registrar)");
            return;
        }

        AnimPlayback.RestoreAnimatorSpeed(nac);
        nac.CrossFadeInFixedTime("sit", LocomotionCrossFadeSettings.FixedDuration);
    }

    /// <summary>
    /// Posture sit/stand through <see cref="IAnimationManager"/> when the pawn is registered; names object/race/state on failure.
    /// </summary>
    static bool TryPlayPostureAnimatorState(Entity entity, string stateName)
    {
        IAnimationManager animations = ControllerPacketServices.Animations;
        if (entity?.Identity == null || animations == null || string.IsNullOrEmpty(stateName))
            return false;

        int objectId = entity.Identity.Id;
        if (animations.GetRegisteredController(objectId) == null)
            return false;

        if (!animations.TryPlayExactAnimatorState(objectId, stateName, out _))
        {
            Debug.LogError(
                "[ChangeWaitType] posture animation missing objectId=" + objectId
                + " race=" + entity.RaceId + " controller state=" + stateName);
        }

        return true;
    }
}
