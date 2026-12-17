using System;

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
}