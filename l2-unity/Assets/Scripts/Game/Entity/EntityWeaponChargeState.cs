/// <summary>Clears soulshot / spiritshot charge flags on lifecycle edges (death, despawn, pooled reuse).</summary>
public static class EntityWeaponChargeState
{
    public static void ClearCharges(Entity entity)
    {
        if (entity == null)
            return;
        entity.IsSoulshotCharged = false;
        entity.IsSpiritshotCharged = false;
        entity.ActiveWeaponChargeSkillId = 0;
        entity.ActiveWeaponChargeShot = default;
        entity.ActiveWeaponChargeUser = ShotUser.Player;
    }
}