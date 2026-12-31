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
}