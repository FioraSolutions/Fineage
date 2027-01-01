/// <summary>
/// Applies Interlude presence-packet abnormal visual masks (<c>NpcInfo</c> / <c>CharInfo</c>)
/// to <see cref="EntityAbnormalVisuals"/> in addition to <see cref="AbnormalStatusUpdate"/> effect rows.
/// </summary>
public static class EntityAbnormalPresenceWire
{
    public static void ApplyAppearanceMask(Entity entity)
    {
        if (entity == null)
            return;

        Appearance appearance = entity.Appearance;
        entity.SetAbnormalEffectMask(appearance != null ? appearance.AbnormalVisualEffectMask : 0u);
    }

    public static void ApplyAppearanceMask(Entity entity, uint normalMask, uint specialMask = 0u)
    {
        if (entity == null)
            return;

        if (entity.Appearance != null)
            entity.Appearance.AbnormalVisualEffectMask = normalMask;

        entity.SetAbnormalEffectMask(normalMask, specialMask);
    }
}