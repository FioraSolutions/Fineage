using System;
using UnityEngine;

/// <summary>
/// Shared soulshot/spiritshot consume and recharge presentation (AttackShot + MagicSkillUse).
/// </summary>
public static class WeaponChargePresentation
{
    /// <summary>EditMode-only: times <see cref="PlayMeleeSoulshotConsume"/> ran (soulshot flash / consume sound).</summary>
    internal static int TestMeleeSoulshotConsumeCount;
    /// <summary>EditMode-only: last charge effect id played on spiritshot magic release (0 if none).</summary>
    internal static int TestSpiritMagicConsumeEffectId;

    public static void PlayMeleeSoulshotConsume(Entity entity)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[WeaponCharge] melee soulshot consume without an attacker");

        TestMeleeSoulshotConsumeCount++;

        int skillId = ResolveMeleeSoulshotImpactSkillId(entity);
        WeaponChargeSkillPlayback.PlayChargeImpactSound(
            entity, WeaponChargeShot.Soulshot, skillId, entity.transform.position, WeaponChargeAudioPhase.MeleeImpactConsume);
    }

    /// <summary>Interlude spiritshot consume on magic cast release (weapon glow flash), before the charge flag clears.</summary>
    public static void PlaySpiritshotConsumeOnMagicRelease(Entity entity, int castSkillId, int castSkillLevel = 1)
    {
        TestSpiritMagicConsumeEffectId = 0;
        if (entity == null || !entity.IsSpiritshotCharged)
            return;
        if (!WeaponChargeSpiritshotConsumeRules.CastPlaysSpiritshotConsumePresentationOnRelease(
                castSkillId, castSkillLevel))
            return;

        WeaponChargeShot shot = entity.ActiveWeaponChargeShot;
        if (shot != WeaponChargeShot.Spiritshot && shot != WeaponChargeShot.BlessedSpiritshot)
        {
            Debug.LogError(
                "[WeaponCharge] spirit charged but ActiveWeaponChargeShot=" + shot +
                " entity=" + entity.name +
                " skillId=" + entity.ActiveWeaponChargeSkillId);
            return;
        }

        int skillId = entity.ActiveWeaponChargeSkillId;
        if (skillId <= 0)
        {
            Debug.LogError(
                "[WeaponCharge] spirit charged without ActiveWeaponChargeSkillId entity=" + entity.name);
            return;
        }

        ShotUser user = entity.ActiveWeaponChargeUser;
        int effectId = WeaponChargeSkill.EffectId(user, shot, skillId);
        TestSpiritMagicConsumeEffectId = effectId;

        EffectManager effects = ControllerPacketServices.Effects;
        if (effects == null)
            return;

        bool hasAttach = WeaponChargeAttach.TryResolve(entity, skillId, out Transform attach);
        if (!hasAttach)
            WeaponChargeAttach.LogAttachFailureOnce(effectId, entity, skillId);

        Vector3 audioPos = hasAttach ? attach.position : entity.transform.position;
        WeaponChargeSkillPlayback.PlayChargeImpactSound(
            entity, shot, skillId, audioPos, WeaponChargeAudioPhase.MagicSpiritConsume);
        if (hasAttach)
            effects.PlayEffect(effectId, attach);
    }

    static int ResolveMeleeSoulshotImpactSkillId(Entity entity)
    {
        if (entity.ActiveWeaponChargeSkillId > 0 &&
            entity.ActiveWeaponChargeShot == WeaponChargeShot.Soulshot)
            return entity.ActiveWeaponChargeSkillId;

        if (entity.ActiveWeaponChargeUser == ShotUser.Beast)
            return MagicSkillUseKindCatalog.ChargeSkillId(ShotUser.Beast, WeaponChargeShot.Soulshot, ItemGrade.none);

        int skillId = ResolveEquippedSoulshotSkill(entity);
        if (skillId <= 0)
            throw new InvalidOperationException(
                "[WeaponCharge] melee soulshot consume without charge skill entity=" + entity.name +
                " — check weapon grade / weapongrp (Data/Meta/interlude_magic_skill_use_kinds.json charge rows).");
        return skillId;
    }

    static int ResolveEquippedSoulshotSkill(Entity entity)
    {
        // A world NPC carries no gear: its soulshot is the no-grade charge (skill 2039), one explicit row of the charge catalog.
        PlayerEntity player = entity as PlayerEntity;
        if (player == null)
            return WeaponChargeSkill.SoulshotSkillIdForGrade(ItemGrade.none);

        // A player consuming a soulshot on a swing holds a weapon with its weapongrp row: anything else is missing data.
        if (player.Gear == null)
            throw new InvalidOperationException("[WeaponCharge] melee soulshot consume: " + entity.name + " has no gear");
        Weapon weapon = player.Gear.EquippedRightHandWeapon;
        if (weapon?.Weapongrp == null)
            throw new InvalidOperationException(
                "[WeaponCharge] melee soulshot consume: " + entity.name + " holds no weapon with a weapongrp row");

        return WeaponChargeSkill.SoulshotSkillIdForGrade(weapon.Weapongrp.Grade);
    }
}