using System;
using UnityEngine;

/// <summary>
/// Shared soulshot/spiritshot consume and recharge presentation (AttackShot + MagicSkillUse).
/// </summary>
public static class WeaponChargePresentation
{
    /// <summary>EditMode-only: times <see cref="PlayMeleeSoulshotConsume"/> ran (soulshot flash / consume sound).</summary>
    internal static int TestMeleeSoulshotConsumeCount;

    public static void PlayMeleeSoulshotConsume(Entity entity)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity), "[WeaponCharge] melee soulshot consume without an attacker");

        TestMeleeSoulshotConsumeCount++;

        int skillId = ResolveEquippedSoulshotSkill(entity);
        if (skillId <= 0)
            throw new InvalidOperationException(
                "[WeaponCharge] melee soulshot consume without charge skill entity=" + entity.name +
                " — check weapon grade / weapongrp (Data/Meta/interlude_magic_skill_use_kinds.json charge rows).");

        // A melee consume is always the equipped weapon's soulshot charge.
        WeaponChargeSkillPlayback.PlayChargeImpactSound(
            WeaponChargeShot.Soulshot,
            skillId,
            entity.transform.position);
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