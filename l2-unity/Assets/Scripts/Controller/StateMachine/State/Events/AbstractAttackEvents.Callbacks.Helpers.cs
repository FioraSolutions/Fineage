using UnityEngine;
using System;

public abstract partial class AbstractAttackEvents
{
    /// <summary>
    /// StartShoot clip event. A physical bow attack (jatk*_bow) releases its arrow at AnimNotify_AttackShot through
    /// HitManager (booked Attack rows ride on the arrow). Only a bow skill clip (SpAtk*_bow, MagicSkillUse, no Attack
    /// packet) still launches its own arrow here; skills are not on the combat pipeline yet.
    /// </summary>
    private void CallBackStartShoot(string animName)
    {
        // Bow / magic: release aim-follow at projectile launch (not during flight).
        CombatPacketServices.Facing?.EndFollow(ResolveFacingObjectId(), "shoot");
        if (!IsBowSkillClip(animName))
            return;

        PlayerEntity player = DomainPacketServices.LocalPlayer;
        Transform target = player != null ? player.Target : null;
        if (player == null || target == null || CombatPacketServices.Hits == null)
            return;

        GameObject arrow = CombatPacketServices.Hits.NockEquippedArrow(player, "skill StartShoot " + animName);
        if (arrow == null)
            return;

        Vector3 startPos = player.GetPositionRightHand();
        // ArrowStick flight = ANProjectile accel (dirMul 3000, fly = sqrt(2·d/3000)), computed in LaunchProjectile.
        ProjectileData settings = new ProjectileData(arrow, target, startPos, target);
        settings.impactType = ProjectileImpactType.ArrowStick;
        ProjectilePacketServices.Projectiles.LaunchProjectile(arrow, startPos, target, settings);
        player.ReleaseEtcItem();
    }

    /// <summary>LoadArrow clip event of a bow skill clip: nock the equipped arrow (paperdoll lhand).</summary>
    private void CallBackLoadArrow(string animName)
    {
        if (!IsBowSkillClip(animName))
            return;
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null || CombatPacketServices.Hits == null)
            return;
        // After release the flying arrow is no longer the hand item. Do not nock a new
        // one until the next bow clip starts (LoadArrow in this same shot would look stuck).
        if (player.EtcItemReleased)
            return;
        CombatPacketServices.Hits.NockEquippedArrow(player, "skill LoadArrow " + animName);
    }

    bool IsBowSkillClip(string animName)
    {
        if (string.IsNullOrEmpty(animName) || !animName.StartsWith("SpAtk", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (Animation special in _specialsBows)
        {
            if (animName == special.ToString() && special.Type == TypesAnimation.BowAttack)
                return true;
        }
        return false;
    }

    private static bool IsMeleeAttackShotAnim(string animName, PlayerEntity player)
    {
        if (string.IsNullOrEmpty(animName))
        {
            return false;
        }

        if (player != null && CombatStyleEntity.IsRanged(player))
        {
            return false;
        }

        // SpAtk06 (AnimationCombo_Interlude "X": Ultimate Evasion, Dash, Focus Chance,
        // Escape Shackle) is a self-buff gesture in every race — hands up, no weapon
        // contact.
        if (animName.IndexOf("SpAtk06", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        bool isJatk = animName.IndexOf("jatk", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool isSpAtk = animName.IndexOf("SpAtk", System.StringComparison.OrdinalIgnoreCase) >= 0;
        return isJatk || isSpAtk;
    }
}
