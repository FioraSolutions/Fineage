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

    public virtual void Initialize()
    {
        _lastAnimationVariableName = "wait_hand";
        if (!TryGetAnimator() || _animator.runtimeAnimatorController == null)
            return;
        SkillAnimationDatabase.LoadRaceAnimations(_animator.runtimeAnimatorController.name);

        // Re-entrant: pooled NPC/monster call Initialize again on each spawn.
        _base_motion.Clear();
        _base_motion["CastMid"] = BASE_MOTION_CAST_MID;
        _base_motion["CastEnd"] = BASE_MOTION_END;
        _base_motion["MagicShoot"] = BASE_MOTION_MAGIC_SHOOT;

        // Создаем экземпляр оверрайда на основе текущего контроллера (#2618: materialize on main thread before graph eval).
        if (_animator.runtimeAnimatorController is AnimatorOverrideController existingOverride)
        {
            _overrideController = existingOverride;
            AnimatorOverrideControllerRuntime.MaterializeOnMainThread(_overrideController);
        }
        else
        {
            _overrideController = AnimatorOverrideControllerRuntime.CreateRuntimeWrap(_animator.runtimeAnimatorController);
            _animator.runtimeAnimatorController = _overrideController;
        }

        // Leave death/corpse pose behind when reusing from ObjectPool.
        if (_animator != null)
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

        _castPlayable ??= new CastClipPlayable();
        _castPlayable.Bind(this, _animator);
    }

    void EnsureCastPlayable()
    {
        if (_castPlayable != null)
            return;
        if (!TryGetAnimator())
            return;
        _castPlayable = new CastClipPlayable();
        _castPlayable.Bind(this, _animator);
    }

    void Update()
    {
        // The graph self-evaluates in GameTime mode; this is the playable's per-frame step (phase
        // done, event dispatch). A caller that drives the graph by hand gets both through
        // CastClipPlayable.Evaluate, which is the same production step.
        _castPlayable?.Tick();
        StepRunWatchdog();
    }

    /// <summary>
    /// The run watchdog's frame step for this pawn (#2226 5b S4), right after the phase step on the same clock: a run whose
    /// plan deadline passed with no phase finish ends Expired. No manager bound: no runs to watch.
    /// </summary>
    void StepRunWatchdog()
    {
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null || !TryGetAnimator())
            return;
        if (!_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null)
            return;
        if (!TryGetObjectIdParameter(out int objectId))
            return;
        animations.ExpireOverdueRun(objectId);
    }

    bool TryGetObjectIdParameter(out int objectId)
    {
        objectId = 0;
        AnimatorControllerParameter[] parameters = _animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name != AnimatorUtils.OBJECT_ID
                || parameters[i].type != AnimatorControllerParameterType.Int)
                continue;
            objectId = _animator.GetInteger(AnimatorUtils.OBJECT_ID);
            return true;
        }

        return false;
    }

    protected void OnDestroy()
    {
        _castPlayable?.Dispose();
        _castPlayable = null;
    }
}
