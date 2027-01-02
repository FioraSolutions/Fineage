/// <summary>
/// Applies Interlude <c>PcSocialHide*</c> while a pawn plays a wire <c>SocialAction</c> gesture (#2864).
/// </summary>
public static class SocialActionWeaponPresentation
{
    public static void ApplyForWireAction(Entity entity, int wireSocialActionId)
    {
        if (entity?.Gear == null)
            return;

        if (!InterludeSocialWeaponHideCatalog.TryGetPlayerHideFlags(
                wireSocialActionId, out bool hideRight, out bool hideLeft))
            return;

        entity.Gear.ApplySocialWeaponMeshHide(hideRight, hideLeft);
    }

    /// <summary>Retail <c>AnimEnd</c> hand-mesh visibility reset after a social gesture.</summary>
    public static void Clear(Entity entity)
    {
        entity?.Gear?.ClearSocialWeaponMeshHide();
    }
}