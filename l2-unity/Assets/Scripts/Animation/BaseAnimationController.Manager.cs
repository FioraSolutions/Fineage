using System;
using UnityEngine;

public partial class BaseAnimationController
{
    IAnimationManager _animationManager;

    /// <summary>
    /// Spawn/bootstrap must set this before the pawn's <see cref="Animator"/> can enter states that call into the roster.
    /// </summary>
    public void SetAnimationManager(IAnimationManager manager)
    {
        _animationManager = manager;
    }

    /// <summary>The animation roster this pawn was wired to at spawn (not the game-scope packet bridge).</summary>
    public IAnimationManager RequireAnimationManager()
    {
        if (_animationManager == null)
        {
            throw new InvalidOperationException(
                "[MotionPipeline] pawn '" + gameObject.name + "' objectId=" + _objectId
                + " has no IAnimationManager — spawn must call SetAnimationManager before the Animator activates.");
        }

        return _animationManager;
    }

    /// <summary>True when this pawn was wired to a roster at spawn.</summary>
    public bool TryGetAnimationManager(out IAnimationManager manager)
    {
        manager = _animationManager;
        return manager != null;
    }

    /// <summary>Resolve the roster for animator state machine behaviours on this hierarchy.</summary>
    public static IAnimationManager RequireAnimationManager(Animator animator)
    {
        if (animator == null)
        {
            throw new InvalidOperationException(
                "[MotionPipeline] RequireAnimationManager called with a null Animator.");
        }

        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body == null)
        {
            throw new InvalidOperationException(
                "[MotionPipeline] animator '" + animator.name
                + "' has no BaseAnimationController — spawn did not bind the motion body.");
        }

        return body.RequireAnimationManager();
    }

    /// <summary>
    /// SMB / cast teardown path: false when the animator is inactive or not wired yet; logs only for active spawned pawns.
    /// </summary>
    public static bool TryResolveAnimationManager(Animator animator, out IAnimationManager manager)
    {
        manager = null;
        if (animator == null)
            return false;

        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body == null)
        {
            if (ShouldLogMissingAnimationManager(animator, null))
            {
                Debug.LogError(
                    "[MotionPipeline] animator '" + animator.name
                    + "' has no BaseAnimationController — spawn did not bind the motion body.");
            }

            return false;
        }

        if (body.TryGetAnimationManager(out manager))
            return true;

        if (ShouldLogMissingAnimationManager(animator, body))
        {
            Debug.LogError(
                "[MotionPipeline] pawn '" + body.gameObject.name + "' objectId=" + body.ObjectId
                + " has no IAnimationManager — spawn must call SetAnimationManager before the Animator activates.");
        }

        return false;
    }

    static bool ShouldLogMissingAnimationManager(Animator animator, BaseAnimationController body)
    {
        if (animator == null)
            return false;
        if (!animator.isActiveAndEnabled)
            return false;
        GameObject subject = body != null ? body.gameObject : animator.gameObject;
        return subject != null && subject.activeInHierarchy;
    }

    public static void StateMachineStopCurrentAnimation(
        Animator animator,
        string parameterName,
        string runName = "")
    {
        if (!TryResolveAnimationManager(animator, out IAnimationManager manager))
            return;

        manager.StopCurrentAnimation(AnimatorUtils.GetObjectId(animator), parameterName, runName);
    }

    public static void StateMachineStopMonsterCurrentAnimation(Animator animator, string parameterName)
    {
        if (!TryResolveAnimationManager(animator, out IAnimationManager manager))
            return;

        manager.StopMonsterCurrentAnimation(AnimatorUtils.GetObjectId(animator), parameterName);
    }
}