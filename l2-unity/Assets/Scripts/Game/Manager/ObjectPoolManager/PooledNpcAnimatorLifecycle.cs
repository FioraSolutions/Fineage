using UnityEngine;

/// <summary>
/// Single reset path for pooled NPC / monster / user animators (#2124).
/// A corpse returns with Death held at speed 0; checkout and spawn must never hand that Animator to a living pawn.
/// </summary>
public static class PooledNpcAnimatorLifecycle
{
    public static bool AppliesTo(ObjectType tag) =>
        tag == ObjectType.Npc || tag == ObjectType.Monster || tag == ObjectType.User;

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
            animator.Rebind();
            animator.Update(0f);
        }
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