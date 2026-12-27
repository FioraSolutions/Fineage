using UnityEngine;

/// <summary>
/// Single reset path for pooled NPC / monster / user animators (#2124).
/// A corpse returns with Death held at speed 0; checkout and spawn must never hand that Animator to a living pawn.
/// </summary>
public static class PooledNpcAnimatorLifecycle
{
    public static bool AppliesTo(ObjectType tag) =>
        tag == ObjectType.Npc || tag == ObjectType.Monster || tag == ObjectType.User;

    public static void DisposeMotionGraphs(GameObject root)
    {
        if (root == null)
            return;

        BaseAnimationController[] controllers = root.GetComponentsInChildren<BaseAnimationController>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null)
                controllers[i].DisposeMotionGraphForPool();
        }
    }

    public static void ResetAnimators(GameObject root)
    {
        if (root == null)
            return;

        ClearEntityDeathFlags(root);

        Animator[] animators = root.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || animator.runtimeAnimatorController == null)
                continue;

            AnimPlayback.RestoreAnimatorSpeed(animator);
            // Rebind/Play/Update on an inactive pooled instance log
            // "Game object with animator is inactive" / "Can't call Animator.Update on inactive object" (#2503, #2599).
            // ReturnToPool resets while active (before SetActive(false)); spawn re-applies base wait after SetActive(true).
            if (!animator.isActiveAndEnabled)
                continue;

            animator.Rebind();
            PlayBaseLocomotionState(animator);
            animator.Update(0f);
        }
    }

    /// <summary>Leave pooled death/corpse states — Monster_Basic defaults to wait when present.</summary>
    static void PlayBaseLocomotionState(Animator animator)
    {
        if (animator == null || animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled)
            return;

        int waitHash = Animator.StringToHash("wait");
        if (animator.HasState(0, waitHash))
        {
            animator.Play(waitHash, 0, 0f);
            return;
        }

        int idleHash = Animator.StringToHash("idle");
        if (animator.HasState(0, idleHash))
            animator.Play(idleHash, 0, 0f);
    }

    static void ClearEntityDeathFlags(GameObject root)
    {
        Entity entity = root.GetComponent<Entity>();
        if (entity == null)
            entity = root.GetComponentInChildren<Entity>(true);
        if (entity == null)
            return;

        entity.ActionSlot?.Clear();
    }
}