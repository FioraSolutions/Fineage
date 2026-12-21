using UnityEngine;

/// <summary>Entity-aware entry points for <see cref="CombatDiag"/> (Assembly-CSharp).</summary>
public static class CombatDiagHooks
{
    public static bool IsMeleeEntity(Entity entity) =>
        entity != null && !CombatStyleEntity.IsRanged(entity);

    public static void OnAttackPacket(Entity attacker, Entity target, AttackDto packet)
    {
        if (!CombatDiag.Enabled || attacker == null || packet == null || !IsMeleeEntity(attacker))
            return;

        int attackerId = attacker.Identity != null ? attacker.Identity.Id : 0;
        int targetId = target != null && target.Identity != null ? target.Identity.Id : packet.TargetId;
        int hitCount = AttackHitPresentation.CountHits(packet);
        Hit first = AttackHitPresentation.ResolveHit(packet, 0);
        bool soulshot = first != null && first.hasSoulshot();
        float pAtkSpd = AttackTimingHelper.ResolvePAtkSpd(attacker);
        float cycleMs = AttackTimingHelper.ResolveAttackCycleMs(attacker, null);
        int statsPAtkSpd = attacker.Stats != null ? attacker.Stats.PAtkSpd : 0;
        float basePAtkSpd = attacker.Stats != null ? attacker.Stats.BasePAtkSpeed : 0f;
        DescribeWeapon(attacker, out string suffix, out int handness);
        string weaponType = ResolveWeaponType(attacker);
        CombatDiag.MeleeAttackPacket(
            attackerId,
            targetId,
            hitCount,
            soulshot,
            pAtkSpd,
            cycleMs,
            suffix,
            handness,
            ranged: false,
            statsPAtkSpd: statsPAtkSpd,
            basePAtkSpd: basePAtkSpd,
            weaponType: weaponType);
    }

    public static void OnChaseHaltForAttack(Entity entity, string reason, string fromState = null)
    {
        if (!CombatDiag.Enabled || entity == null || !IsMeleeEntity(entity))
            return;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        DescribeWeapon(entity, out string suffix, out int handness);
        CombatDiag.MeleeChaseHalt(id, reason, suffix, handness, fromState);
    }

    public static void OnAnimEnd(
        Entity entity,
        string animName,
        float elapsedMs,
        float cycleMs,
        float animNorm,
        string reason)
    {
        if (!CombatDiag.Enabled || entity == null || !IsMeleeEntity(entity))
            return;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        DescribeWeapon(entity, out string suffix, out int handness);
        CombatDiag.MeleeAnimEnd(id, animName, elapsedMs, cycleMs, animNorm, reason, suffix, handness);
    }

    public static void OnMeleeAttackStart(Entity attacker, Entity target, float distUu)
    {
        if (!CombatDiag.Enabled || attacker == null || !IsMeleeEntity(attacker))
            return;
        int attackerId = attacker.Identity != null ? attacker.Identity.Id : 0;
        int targetId = target != null && target.Identity != null ? target.Identity.Id : 0;
        CombatStyleProfile style = CombatStyleEntity.From(attacker);
        DescribeWeapon(attacker, out string suffix, out int handness);
        CombatDiag.MeleeAttackStart(attackerId, targetId, distUu, style.AttackRangeUu, suffix, handness);
    }

    public static void OnAnimTrigger(Entity entity, string clipOrTrigger, float cycleMs, string who)
    {
        if (!CombatDiag.Enabled || entity == null || !IsMeleeEntity(entity))
            return;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        DescribeWeapon(entity, out string suffix, out int handness);
        CombatDiag.MeleeAnimTrigger(id, clipOrTrigger, cycleMs, suffix, handness, who);
    }

    public static void OnAnimClip(
        Entity entity,
        string clipName,
        float clipLenSec,
        float animatorRate,
        float cycleMs)
    {
        if (!CombatDiag.Enabled || entity == null || !IsMeleeEntity(entity))
            return;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        DescribeWeapon(entity, out string suffix, out int handness);
        CombatDiag.MeleeAnimClip(id, clipName, clipLenSec, animatorRate, cycleMs, suffix, handness);
    }

    public static void OnAttackShot(Entity entity, int hitIndex, string clipId)
    {
        if (!CombatDiag.Enabled || entity == null || !IsMeleeEntity(entity))
            return;
        int id = entity.Identity != null ? entity.Identity.Id : 0;
        DescribeWeapon(entity, out string suffix, out int handness);
        CombatDiag.MeleeAttackShot(id, hitIndex, clipId, suffix, handness);
    }

    public static void OnHitShown(Entity attacker, Entity target, Hit hit, int hitIndex, int hitCount, string via)
    {
        if (!CombatDiag.Enabled || attacker == null || hit == null || !IsMeleeEntity(attacker))
            return;
        int attackerId = attacker.Identity != null ? attacker.Identity.Id : 0;
        int targetId = target != null && target.Identity != null ? target.Identity.Id : hit.TargetId;
        DescribeWeapon(attacker, out string suffix, out int handness);
        CombatDiag.MeleeHitShown(
            attackerId,
            targetId,
            hitIndex,
            hitCount,
            hit.Damage,
            hit.isMiss(),
            hit.isCrit(),
            hit.hasSoulshot(),
            suffix,
            handness,
            via);
    }

    public static void OnHitFeedback(Entity attacker, int targetId, bool soulshotFx, bool impactFx, string cueKind)
    {
        if (!CombatDiag.Enabled || attacker == null || !IsMeleeEntity(attacker))
            return;
        int attackerId = attacker.Identity != null ? attacker.Identity.Id : 0;
        DescribeWeapon(attacker, out string suffix, out int handness);
        CombatDiag.MeleeHitFeedback(attackerId, targetId, soulshotFx, impactFx, cueKind, suffix, handness);
    }

    public static void DescribeWeapon(Entity entity, out string weaponSuffix, out int handness)
    {
        CombatStyleProfile style = CombatStyleEntity.From(entity);
        weaponSuffix = style.AnimSuffix;
        handness = ResolveHandness(entity);
    }

    static int ResolveHandness(Entity entity)
    {
        if (entity?.Gear == null)
            return -1;

        Weapon weapon = entity.Gear.EquippedRightHandWeapon
            ?? entity.Gear.EquippedLeftHandWeapon
            ?? entity.Gear.EquippedLeftHandShield;
        if (weapon?.Weapongrp != null)
            return weapon.Weapongrp.Handness;

        if (CombatStyleEntity.From(entity) == CombatStyleProfile.BareHand)
            return 3;

        return -1;
    }

    static string ResolveWeaponType(Entity entity)
    {
        if (entity?.Gear == null)
            return "none";

        Weapon weapon = entity.Gear.EquippedRightHandWeapon
            ?? entity.Gear.EquippedLeftHandWeapon
            ?? entity.Gear.EquippedLeftHandShield;
        if (weapon?.Weapongrp != null)
            return weapon.Weapongrp.WeaponType.ToString();

        return "fist";
    }
}