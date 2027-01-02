using System;
using System.Collections.Generic;
using UnityEngine;

public partial class BaseAnimationController : AnimationEventsBase, IAnimationController
{
    protected bool TryGetAnimator()
    {
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>(true);
        return _animator != null;
    }

    protected virtual bool PreloadRaceSkillAnimationsOnInitialize =>
        LobbyPawnAnimationPolicy.ShouldPreloadRaceSkillAnimations(gameObject);

    public virtual void Initialize()
    {
        ClearGestureTracking();
        _castPlayable?.Dispose();
        _castPlayable = null;
        ReleaseRetiredController();
        _lastAnimationVariableName = "wait_hand";
        if (!TryGetAnimator() || _animator.runtimeAnimatorController == null)
            return;
        RuntimeAnimatorController onAnimator = _animator.runtimeAnimatorController;
        if (_originalRaceAnimatorController == null
            && !AnimatorOverrideControllerRuntime.IsMarkedDisposable(onAnimator))
            _originalRaceAnimatorController = onAnimator;

        if (_overrideController != null
            && _overrideController != onAnimator
            && AnimatorOverrideControllerRuntime.IsMarkedDisposable(_overrideController))
        {
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(_overrideController);
            if (_runtimeWrap == _overrideController)
                _runtimeWrap = null;
            _overrideController = null;
        }

        RuntimeAnimatorController source = _originalRaceAnimatorController != null
            ? _originalRaceAnimatorController
            : onAnimator;
        bool social = AnimatorOverrideControllerRuntime.IsSocialRuntimeController(onAnimator);

        if (PreloadRaceSkillAnimationsOnInitialize)
        {
            if (_hasCharacterRace)
                SkillAnimationDatabase.LoadRaceAnimations(_characterRace);
            else if (TryGetRaceTokenForClipLookup(out string raceToken))
                SkillAnimationDatabase.LoadRaceAnimations(raceToken);
            else if (source != null)
                SkillAnimationDatabase.LoadRaceAnimations(source.name);
        }

        // Re-entrant: pooled NPC/monster call Initialize again on each spawn.
        _base_motion.Clear();
        _base_motion["CastMid"] = BASE_MOTION_CAST_MID;
        _base_motion["CastEnd"] = BASE_MOTION_END;
        _base_motion["MagicShoot"] = BASE_MOTION_MAGIC_SHOOT;

        CacheObjectIdParameter();

        AnimatorOverrideController previousOwned = _overrideController;
        AnimatorOverrideController target;
        if (GetComponent<UserEntity>() != null || onAnimator is not AnimatorOverrideController)
        {
            target = AnimatorOverrideControllerRuntime.CreateRuntimeWrap(source);
            _runtimeWrap = target;
        }
        else
        {
            // NPC locomotion swaps stay; only a social copy goes back to the original.
            target = (AnimatorOverrideController)(social ? source : onAnimator);
            AnimatorOverrideControllerRuntime.MaterializeOnMainThread(target);
        }

        _overrideController = target;
        AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, target, forceRebind: true);
        if (onAnimator != target)
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(onAnimator);
        if (previousOwned != null
            && previousOwned != target
            && previousOwned != onAnimator
            && AnimatorOverrideControllerRuntime.IsMarkedDisposable(previousOwned))
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(previousOwned);

        // Leave death/corpse pose behind when reusing from ObjectPool.
        // InitializeNpcAnimation runs while the pooled instance is still inactive;
        // Rebind/Update on an inactive Animator logs "Can't call Animator.Update on inactive object" (#2599).
        if (_animator != null && _animator.isActiveAndEnabled)
        {
            _animator.Rebind();
            _animator.Update(0f);
            if (_objectId > 0)
                DriveInt(AnimatorUtils.OBJECT_ID, _objectId);
        }

        UserEntity user = GetComponent<UserEntity>();
        if (user == null)
            user = GetComponentInParent<UserEntity>();
        PlayerEntity player = GetComponent<PlayerEntity>();
        if (player == null)
            player = GetComponentInParent<PlayerEntity>();
        if (user != null || player != null)
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    void BindCastPlayableWhenActive()
    {
        if (!TryGetAnimator() || _animator.runtimeAnimatorController == null)
            return;
        // MotionBoneScale.BindBones needs stream handles; bind only when the Animator can sample (#2599).
        if (!_animator.isActiveAndEnabled)
            return;
        // Spawn records the bare-pawn rig before gear; if bind runs earlier (EditMode activation order or a missed
        // EnsureForBarePawn), record or build it here instead of failing the cast graph (#3095 MotionPipeline cluster).
        if (!MotionGraphAvatar.HasRecordedRig(_animator))
            MotionGraphAvatar.Ensure(_animator);
        _castPlayable ??= new CastClipPlayable();
        _castPlayable.Bind(this, _animator);
        if (!_animator.IsInTransition(0))
        {
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != 0)
                _castPlayable.SnapToState(state.fullPathHash, state.normalizedTime);
        }
    }

    void EnsureCastPlayable()
    {
        if (_castPlayable != null)
            return;
        BindCastPlayableWhenActive();
    }

    void Update()
    {
        // The graph self-evaluates in GameTime mode; this is the playable's per-frame step (phase
        // done, event dispatch). A caller that drives the graph by hand gets both through
        // CastClipPlayable.Evaluate, which is the same production step. The cast graph is bound only
        // when a cast phase plays (TryPlayCastPhase / OnSpawnActivated), not on every frame — combat
        // triggers and empty updates must not imply an active cast overlay (#2809).
        LogMissingCastGraphOnceWhenSpawnedActive();
        _castPlayable?.Tick();
        StepGestureReturn();
        ProcessDeathPoseHoldRequest();
        StepRunWatchdog();
    }

    void LogMissingCastGraphOnceWhenSpawnedActive()
    {
        if (_castPlayable != null || _spawnMissingGraphLogged)
            return;
        if (!TryGetAnimator() || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            return;
        Entity entity = GetComponent<Entity>();
        if (entity == null)
            entity = GetComponentInParent<Entity>();
        // Remote users intentionally defer cast graph bind until the first cast overlay (#2403 / WeaponPoseSpawn tests).
        if (entity is UserEntity)
            return;
        if (entity != null && EntityActionVisual.UsesCreatureAnim(entity) && entity is not UserEntity)
            return;
        if (LobbyPawnAnimationPolicy.IsLobbyPresentationPawn(gameObject))
            return;
        _spawnMissingGraphLogged = true;
        int id = entity != null && entity.Identity != null ? entity.Identity.Id : _objectId;
        Debug.LogError(
            "[MotionPipeline] Active spawned pawn id=" + id + " go=" + name
            + " has no cast motion graph — OnSpawnActivated() must run after SetActive(true).");
    }

    /// <summary>
    /// The run watchdog's frame step for this pawn (#2226 5b S4), right after the phase step on the same clock: a run whose
    /// plan deadline passed with no phase finish ends Expired. No manager bound: no runs to watch.
    /// </summary>
    bool _objectIdParameterCached;

    void StepRunWatchdog()
    {
        if (_animationManager == null || !TryGetAnimator())
            return;
        IAnimationManager animations = _animationManager;
        if (!_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            return;
        if (!_objectIdParameterCached)
            CacheObjectIdParameter();
        if (_objectId > 0)
        {
            animations.ExpireOverdueRun(_objectId);
            return;
        }

        if (!_hasObjectIdParameter)
            return;
        if (!AnimatorNonTriggerParameters.CanSample(_animator))
            return;
        animations.ExpireOverdueRun(AnimatorUtils.GetObjectId(_animator));
    }

    void CacheObjectIdParameter()
    {
        _hasObjectIdParameter = false;
        _objectIdParameterHash = 0;
        _objectIdParameterCached = false;
        if (!AnimatorNonTriggerParameters.CanSample(_animator))
            return;
        _objectIdParameterCached = true;
        AnimatorControllerParameter[] parameters = _animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.name != AnimatorUtils.OBJECT_ID
                || parameter.type != AnimatorControllerParameterType.Int)
                continue;
            _hasObjectIdParameter = true;
            _objectIdParameterHash = parameter.nameHash;
            return;
        }
    }

    protected void OnDestroy()
    {
        ClearSpawnIdentity();
        ReleaseRetiredController();
        if (TryGetAnimator())
        {
            RuntimeAnimatorController onAnimator = _animator.runtimeAnimatorController;
            if (onAnimator != null
                && onAnimator != _overrideController
                && AnimatorOverrideControllerRuntime.IsMarkedDisposable(onAnimator))
                AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(onAnimator);
        }

        if (_overrideController != null
            && !LobbyPawnAnimatorSetup.IsSharedAnimatorController(_overrideController))
        {
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(_overrideController);
        }

        _castPlayable?.Dispose();
        _castPlayable = null;
    }
}