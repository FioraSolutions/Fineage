using System;
using UnityEngine;

public abstract partial class AnimationEventsBase : MonoBehaviour
{
    public void AttackShot(string animationName)
    {
        animationName = NormalizeAnimationEventName(animationName);
        OnAnimationAttackShot?.Invoke(animationName);
    }

    public void OnAnimationHit(string animationName)
    {
        animationName = NormalizeAnimationEventName(animationName);
        OnAnimationStartHit?.Invoke(animationName);
    }

    public void OnAnimationAttackHitEnd(string animationName)
    {
        OnAnimationFinishedHit?.Invoke(animationName);
    }

    /// <summary>
    /// Receiver for the legacy clip event baked into imported bow clips. Nothing listens: the arrow is nocked at
    /// AnimNotify_AttackPreShot and released at AnimNotify_AttackShot by HitManager (anim-sequence-notifies.tsv).
    /// </summary>
    public void OnAnimationLoadArrow(string animationName)
    {
    }
}
