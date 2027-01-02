/// <summary>
/// Shared rules for removing a projectile from <see cref="ProjectileManager"/> after impact or cancel.
/// ArrowStick prefabs remain visible and are parented on the target mob by <see cref="HitManager"/>.
/// </summary>
public static class ProjectileImpactTeardown
{
    public static bool ShouldHideVisualsOnRemoval(ProjectileImpactType impactType) =>
        impactType != ProjectileImpactType.ArrowStick;

    public static bool ShouldDestroyPrefabOnRemoval(ProjectileImpactType impactType) =>
        impactType == ProjectileImpactType.EffectOnly;
}