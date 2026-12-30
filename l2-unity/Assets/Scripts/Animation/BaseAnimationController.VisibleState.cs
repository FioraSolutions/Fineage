using UnityEngine;
using UnityEngine.Animations;

public readonly struct VisibleLayerState
{
    public AnimatorStateInfo Current { get; }
    public bool InTransition { get; }
    public AnimatorStateInfo Next { get; }

    public VisibleLayerState(AnimatorStateInfo current, bool inTransition, AnimatorStateInfo next)
    {
        Current = current;
        InTransition = inTransition;
        Next = next;
    }

    public bool IsCurrentNamed(string stateName)
    {
        return !string.IsNullOrEmpty(stateName) && Current.IsName(stateName);
    }

    public bool IsCurrentOrNextNamed(string stateName)
    {
        if (IsCurrentNamed(stateName))
            return true;
        return InTransition && !string.IsNullOrEmpty(stateName) && Next.IsName(stateName);
    }
}

public partial class BaseAnimationController
{
    /// <summary>
    /// Layer state that actually drives the skeleton: graph controller playable when bound, else the Animator.
    /// </summary>
    public VisibleLayerState GetVisibleState(int layer = 0)
    {
        if (_castPlayable != null && _castPlayable.IsGraphAlive && _castPlayable.TryGetVisibleLayerState(layer, out VisibleLayerState graphState))
            return graphState;

        if (!TryGetAnimator() || _animator == null)
            return default;

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(layer);
        bool trans = _animator.IsInTransition(layer);
        AnimatorStateInfo next = trans ? _animator.GetNextAnimatorStateInfo(layer) : default;
        return new VisibleLayerState(current, trans, next);
    }
}