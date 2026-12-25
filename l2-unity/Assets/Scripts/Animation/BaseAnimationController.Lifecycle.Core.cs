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
        ReleaseRetiredController();
        _lastAnimationVariableName = "wait_hand";
        if (!TryGetAnimator() || _animator.runtimeAnimatorController == null)
            return;
        if (PreloadRaceSkillAnimationsOnInitialize)
            SkillAnimationDatabase.LoadRaceAnimations(_animator.runtimeAnimatorController.name);

        // Re-entrant: pooled NPC/monster call Initialize again on each spawn.
        _base_motion.Clear();
        _base_motion["CastMid"] = BASE_MOTION_CAST_MID;
        _base_motion["CastEnd"] = BASE_MOTION_END;
        _base_motion["MagicShoot"] = BASE_MOTION_MAGIC_SHOOT;

        CacheObjectIdParameter();

        RuntimeAnimatorController previousController = _animator.runtimeAnimatorController;
        bool needsIndependentRuntimeCopy = GetComponent<UserEntity>() != null
            || previousController is not AnimatorOverrideController;

        if (needsIndependentRuntimeCopy)
        {
            _overrideController = AnimatorOverrideControllerRuntime.CreateRuntimeWrap(previousController);
            _runtimeWrap = _overrideController;
            AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, _overrideController, forceRebind: true);
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(previousController);
        }
        else
        {
            _overrideController = (AnimatorOverrideController)previousController;
            AnimatorOverrideControllerRuntime.MaterializeOnMainThread(_overrideController);
        }

        // Leave death/corpse pose behind when reusing from ObjectPool.
        // InitializeNpcAnimation runs while the pooled instance is still inactive;
        // Rebind/Update on an inactive Animator logs "Can't call Animator.Update on inactive object" (#2599).
        if (_animator != null && _animator.isActiveAndEnabled)
        {
            _animator.Rebind();
            _animator.Update(0f);
        }

        // Local player: defer CastClip graph until first cast (CPU), but never CullCompletely —
        // wall-clock CastSync can report phaseDone while bones stay frozen when bounds cull.
        _castIdleSkip = GetComponent<UserEntity>() != null;
        if (_castIdleSkip)
        {
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _castPlayable?.Dispose();
            _castPlayable = null;
            return;
        }

        // Re-entrant pool reuse must re-bind bone scale lock (rig may have changed; #2307 fail-fast).
        BindCastPlayableWhenActive();
    }

    void EnsureCastPlayable()
    {
        if (_castPlayable != null)
            return;
        BindCastPlayableWhenActive();
    }

    void BindCastPlayableWhenActive()
    {
        if (!TryGetAnimator() || _animator.runtimeAnimatorController == null)
            return;
        // MotionBoneScale.BindBones needs stream handles; bind only when the Animator can sample (#2599).
        if (!_animator.isActiveAndEnabled)
            return;
        _castPlayable ??= new CastClipPlayable();
        _castPlayable.Bind(this, _animator);
        // A remote player skips the graph in Initialize and binds it later, after the spawn snap has already put
        // the Animator in wait_<weapon>. Bind copies that state onto the new controller playable but does not
        // evaluate it (commit stays false: the hero binds while still in the default wait_hand). Until the graph
        // is evaluated its current state is still the default, so commit the copied state here.
        if (_castIdleSkip && !_animator.IsInTransition(0))
        {
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != 0)
                _castPlayable.SnapToState(state.fullPathHash, state.normalizedTime);
        }
    }

    void Update()
    {
        // The graph self-evaluates in GameTime mode; this is the playable's per-frame step (phase
        // done, event dispatch). A caller that drives the graph by hand gets both through
        // CastClipPlayable.Evaluate, which is the same production step.
        EnsureCastPlayable();
        _castPlayable?.Tick();
        StepRunWatchdog();
    }

    /// <summary>
    /// The run watchdog's frame step for this pawn (#2226 5b S4), right after the phase step on the same clock: a run whose
    /// plan deadline passed with no phase finish ends Expired. No manager bound: no runs to watch.
    /// </summary>
    bool _objectIdParameterCached;

    void StepRunWatchdog()
    {
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null || !TryGetAnimator())
            return;
        if (!_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            return;
        if (!_objectIdParameterCached)
            CacheObjectIdParameter();
        if (!_hasObjectIdParameter)
            return;
        animations.ExpireOverdueRun(_animator.GetInteger(_objectIdParameterHash));
    }

    void CacheObjectIdParameter()
    {
        _hasObjectIdParameter = false;
        _objectIdParameterHash = 0;
        _objectIdParameterCached = false;
        if (_animator == null || !_animator.isActiveAndEnabled)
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
        ReleaseRetiredController();
        if (_overrideController != null
            && !LobbyPawnAnimatorSetup.IsSharedAnimatorController(_overrideController))
        {
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(_overrideController);
        }

        _castPlayable?.Dispose();
        _castPlayable = null;
    }
}
