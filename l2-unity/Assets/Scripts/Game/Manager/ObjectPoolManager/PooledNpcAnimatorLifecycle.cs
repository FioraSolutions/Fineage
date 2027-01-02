using UnityEngine;

/// <summary>
/// Single reset path for pooled NPC / monster / user animators (#2124).
/// A corpse returns with Death held at speed 0; checkout and spawn must never hand that Animator to a living pawn.
/// Pick volumes are not synced here — <see cref="EntitySpawnShared.ApplyNpcPickVolume"/> at spawn and
/// <see cref="Entity.SetDead"/> → <see cref="NpcPickVolumeLifeSync.SyncForEntity"/> own living/corpse alignment (#3048).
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

    /// <summary>
    /// Pool return while the instance may still be active: hold corpse Death at speed 0, never rebind on inactive.
    /// </summary>
    public static void ResetAnimatorsForPoolReturn(GameObject root) => ResetAnimatorsInternal(root, poolReturn: true);

    /// <summary>Spawn finalize / idle bootstrap / editor harness: respect <see cref="Entity.GetDead"/> for living vs corpse.</summary>
    public static void ResetAnimators(GameObject root) => ResetAnimatorsInternal(root, poolReturn: false);

    static void ResetAnimatorsInternal(GameObject root, bool poolReturn)
    {
        if (root == null)
            return;

        Entity entity = ResolveEntity(root);
        bool pooledCorpseCheckout = !poolReturn
            && entity != null
            && entity.ActionSlot != null
            && entity.ActionSlot.DeathPoseHeld;
        bool living = entity == null || !entity.GetDead() || pooledCorpseCheckout;

        // Caller deactivated the corpse before ReturnToPool (#2599, #2124): the Animator snapshot is
        // already frozen — touching speed / rebind here can drop Death on an inactive hierarchy.
        if (poolReturn && entity != null && entity.GetDead() && !root.activeInHierarchy)
            return;

        if (living)
            PrepareLivingAnimatorReuse(root, entity);
        else if (!poolReturn)
        {
            // Dead spawn initialization — release motion overlays but keep entity death/corpse contract.
            ClearLivingMotionAndAbnormalState(root);
        }

        Animator[] animators = root.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || animator.runtimeAnimatorController == null)
                continue;

            if (living)
                AnimPlayback.RestoreAnimatorSpeed(animator);
            else if (entity != null && entity.ActionSlot != null && entity.ActionSlot.DeathPoseHeld)
                AnimPlayback.SetAnimatorSpeed(animator, 0f);

            // Rebind/Play/Update on an inactive pooled instance log
            // "Game object with animator is inactive" / "Can't call Animator.Update on inactive object" (#2503, #2599).
            // ReturnToPool resets while active (before SetActive(false)); spawn re-applies base wait after SetActive(true).
            if (!living || !animator.isActiveAndEnabled)
                continue;

            animator.Rebind();
            PlayBaseLocomotionState(animator);
            animator.Update(0f);

            if (living && animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death))
                LogLivingStillInDeathAfterReset(root, entity, animator);
        }
    }

    static void PrepareLivingAnimatorReuse(GameObject root, Entity entity)
    {
        ClearEntityDeathFlags(root);
        ClearLivingMotionAndAbnormalState(root);
    }

    static void ClearLivingMotionAndAbnormalState(GameObject root)
    {
        DisposeMotionGraphs(root);
        BaseAnimationController[] controllers = root.GetComponentsInChildren<BaseAnimationController>(true);
        for (int i = 0; i < controllers.Length; i++)
        {
            BaseAnimationController controller = controllers[i];
            if (controller == null)
                continue;
            controller.ClearDeathPoseHoldForNewDeath();
            controller.ClearAbnormalMotionFreeze();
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
        Entity entity = ResolveEntity(root);
        if (entity == null)
            return;

        entity.ActionSlot?.Clear();
    }

    static Entity ResolveEntity(GameObject root)
    {
        Entity entity = root.GetComponent<Entity>();
        if (entity == null)
            entity = root.GetComponentInChildren<Entity>(true);
        return entity;
    }

    static void LogLivingStillInDeathAfterReset(GameObject root, Entity entity, Animator animator)
    {
        PooledInstance pooled = root.GetComponent<PooledInstance>();
        string poolTag = pooled != null ? pooled.Type.ToString() : "(none)";
        int objectId = entity != null && entity.Identity != null ? entity.Identity.Id : 0;
        string prefabName = pooled != null && pooled.SourcePrefab != null ? pooled.SourcePrefab.name : root.name;
        string controllerName = animator.runtimeAnimatorController != null
            ? animator.runtimeAnimatorController.name
            : "(null)";
        Debug.LogError(
            "PooledNpcAnimatorLifecycle: living pooled entity still in "
            + MonsterAnim.Death
            + " after reset id="
            + objectId
            + " prefab="
            + prefabName
            + " controller="
            + controllerName
            + " activeInHierarchy="
            + root.activeInHierarchy
            + " poolTag="
            + poolTag);
    }
}