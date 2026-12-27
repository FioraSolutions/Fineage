using System;
using UnityEngine;

public static partial class EntitySpawnShared
{
    /// <summary>
    /// Shared player/user spawn animation init: pooledAnimator reset + locomotion wait pose (#2403).
    /// Call after gear/visual init and <see cref="RegisterAnimation"/>.
    /// </summary>
    public static void InitializePlayerAnimation(BaseAnimationController controller, Entity entity)
    {
        if (controller == null)
            throw new ArgumentNullException(nameof(controller));
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));

        PlayerIdleAnimationBootstrap.Apply(controller, entity);
    }

    /// <summary>
    /// Re-applies paperdoll weapons after animation registration/bootstrap so meshes and locomotion notifies
    /// bind to this pawn's rig (not a stale <see cref="AnimationPacketServices.PlayerAnimation"/> from lobby).
    /// </summary>
    public static void FinalizePlayerSpawnGear(Entity entity)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));

        Gear gear = entity.GetComponent<Gear>();
        if (gear != null)
            gear.InvalidateHandAttachBones();

        switch (entity)
        {
            case PlayerEntity player:
                player.RefreshVisuals();
                break;
            case UserEntity user:
                user.RefreshVisuals();
                break;
            default:
                Debug.LogError(
                    "[EntitySpawnShared] FinalizePlayerSpawnGear: unsupported entity type "
                    + entity.GetType().Name + " on " + entity.name);
                break;
        }

        InvalidateAnimNotifyRendererCacheForGearChange(entity != null ? entity.gameObject : null);
    }

    public static void InvalidateAnimNotifyRendererCacheForGearChange(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return;
        AnimNotifyPlayback[] notifies = pawnRoot.GetComponentsInChildren<AnimNotifyPlayback>(true);
        for (int i = 0; i < notifies.Length; i++)
            notifies[i]?.InvalidateRendererCacheForGearChange();
    }

    public static void RequireCharacterAnimationAudioHandler(Animator animator)
    {
        if (animator == null)
            return;
        if (animator.GetComponent<CharacterAnimationAudioHandler>() != null)
            return;
        Debug.LogError(
            "[MotionPipeline] Animator GameObject '" + animator.gameObject.name
            + "' is missing CharacterAnimationAudioHandler — add it on the race anim_user / anim_player prefab.");
    }
}