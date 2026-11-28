using UnityEngine;

/// <summary>
/// Remote user's bow SKILL clip (SpAtk*_bow) arrow from its LoadArrow / StartShoot clip events. A physical bow attack
/// (jatk*_bow) is not here: HitManager nocks it at AnimNotify_AttackPreShot, releases it at AnimNotify_AttackShot and
/// shows the booked Attack rows when it arrives.
/// </summary>
public sealed partial class BowArrowVisual
{
    public void TryLoadArrow(UserEntity user, string animName)
    {
        if (user == null || !IsBowSkillShot(user, animName) || CombatPacketServices.Hits == null)
            return;
        CombatPacketServices.Hits.NockEquippedArrow(user, "skill LoadArrow " + animName);
    }

    public void TryShoot(UserEntity user, string animName)
    {
        if (user == null || !IsBowSkillShot(user, animName) || CombatPacketServices.Hits == null)
            return;

        GameObject go = CombatPacketServices.Hits.NockEquippedArrow(user, "skill StartShoot " + animName);
        Transform target = ResolveAimTarget(user);
        if (go == null || target == null || ProjectilePacketServices.Projectiles == null)
            return;

        Vector3 startPos = user.GetPositionRightHand();
        // ArrowStick flight = ANProjectile accel (dirMul 3000, fly = sqrt(2·d/3000)), computed in LaunchProjectile.
        ProjectileData settings = new ProjectileData(go, target, startPos, target);
        settings.impactType = ProjectileImpactType.ArrowStick;
        ProjectilePacketServices.Projectiles.LaunchProjectile(go, startPos, target, settings);
        user.ReleaseEtcItem();
    }
}
