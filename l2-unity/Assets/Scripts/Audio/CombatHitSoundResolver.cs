using UnityEngine;

/// <summary>
/// Interlude melee impact SFX from weapongrp item_sound + target defense_sound / armor, not catalog constants.
/// </summary>
public static class CombatHitSoundResolver
{
    public enum WeaponSoundIndex
    {
        Swing = 0,
        Shing = 1,
        ImpactPrimary = 2,
        ImpactSecondary = 3,
    }

    public static string ResolveFmodEventPath(
        bool criticalHit,
        Entity attacker,
        Entity target,
        int attackerWeaponItemId)
    {
        Weapongrp weaponGrp = null;
        if (attackerWeaponItemId > 0 && TablePacketServices.WeaponGrps != null)
            weaponGrp = TablePacketServices.WeaponGrps.GetWeapon(attackerWeaponItemId);

        string[] defenseSounds = ResolveTargetDefenseSounds(target, out string targetLabel);
        return ResolveFmodEventPathFromData(
            criticalHit, weaponGrp, defenseSounds, targetLabel, attackerWeaponItemId, UnityEngine.Random.Range);
    }

    /// <summary>
    /// [agent 1] What a struck pawn sounds like is the target's own table, not the attacker's: Pawn.uc:3235
    /// <c>GetDefenseItemSound()</c> (and :3238 <c>GetShieldItemSound()</c> for a block) are natives on the
    /// DEFENDER; the attacker side has only the AnimNotify_AttackItem swing (<c>GetAttackItemSound</c>).
    /// A monster's list is npcgrp snd2 (gremlin: MonSound.Hit_Wet_4 / Hit_normal_3 / Hit_Bone_8); a pawn's list is its
    /// worn armor's armorgrp item_sound (armor 21: MonSound.Hit_normal_3 / Hit_normal_12 / Hit_wood_1 / Hit_Shell_1).
    /// Which entry the native picks is not readable (Engine.dll code is packed), so one is picked at random.
    /// A target with no list is an error with its id: it is NOT replaced by an invented armor wave.
    /// </summary>
    public static string[] ResolveTargetDefenseSounds(Entity target, out string targetLabel)
    {
        targetLabel = target != null && target.Identity != null ? "id=" + target.Identity.Id : "id=?";
        if (target == null)
            return null;

        if (target is NpcEntity npc)
        {
            Npcgrp grp = npc.NpcData != null ? npc.NpcData.Npcgrp : null;
            targetLabel += " npcgrp=" + (npc.Identity != null ? npc.Identity.NpcId : 0);
            return grp != null ? grp.DefenseSounds : null;
        }

        PlayerAppearance appearance = target.Appearance as PlayerAppearance;
        if (appearance == null)
        {
            targetLabel += " (no PlayerAppearance)";
            return null;
        }

        int chestId = appearance.Chest;
        targetLabel += " chest=" + chestId;
        if (chestId <= 0 || TablePacketServices.ArmorGrps == null)
            return null;
        Armorgrp armor = TablePacketServices.ArmorGrps.GetArmor(chestId);
        return armor != null ? armor.ItemSounds : null;
    }

    public static string ResolveFmodEventPathFromData(
        bool criticalHit,
        Weapongrp weaponGrp,
        string[] targetDefenseSounds,
        string targetLabel,
        int weaponItemIdForLog,
        System.Func<int, int, int> randomRange)
    {
        // SkillSound.Critical_Hit (skillsoundgrp.tsv rows 120/281: the hit-sound column of the crit skills).
        if (criticalHit)
            return AudioPathResolver.FmodSkillSound("critical_hit");

        string chosenToken = PickDefenseToken(targetDefenseSounds, randomRange);
        if (string.IsNullOrEmpty(chosenToken))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatHitSound: target has no defense sound (npcgrp snd2 / armorgrp item_sound) " + targetLabel
                + ". Using the weapon's item_sound[2]/[3] for this hit; fix the data.");
            chosenToken = ResolveWeaponItemSound(weaponGrp, WeaponSoundIndex.ImpactPrimary, weaponItemIdForLog);
            if (string.IsNullOrEmpty(chosenToken))
                chosenToken = ResolveWeaponItemSound(weaponGrp, WeaponSoundIndex.ImpactSecondary, weaponItemIdForLog);
            if (string.IsNullOrEmpty(chosenToken))
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "CombatHitSound: no impact sound at all " + targetLabel + " weaponItemId=" + weaponItemIdForLog);
                return null;
            }
        }

        if (!InterludeSoundTokenPath.TryFromDatToken(chosenToken, out string path))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatHitSound: unresolved token=\"" + chosenToken + "\" " + targetLabel
                + " weaponItemId=" + weaponItemIdForLog);
            return null;
        }

        if (InterludeSoundTokenPath.IsUiOrInterfaceEvent(path))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatHitSound: refused UI/interface event path=\"" + path + "\" token=\"" + chosenToken
                + "\" " + targetLabel);
            return null;
        }

        return path;
    }

    /// <summary>One non-empty entry of a defense list (random, like the monster's snd2).</summary>
    public static string PickDefenseToken(string[] sounds, System.Func<int, int, int> randomRange)
    {
        if (sounds == null || sounds.Length == 0)
            return null;
        int n = 0;
        for (int i = 0; i < sounds.Length; i++)
            if (!string.IsNullOrWhiteSpace(sounds[i]))
                n++;
        if (n == 0)
            return null;
        int pick = n == 1 || randomRange == null ? 0 : randomRange(0, n);
        for (int i = 0; i < sounds.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(sounds[i]))
                continue;
            if (pick-- == 0)
                return sounds[i].Trim();
        }

        return null;
    }

    public static string ResolveWeaponSwingToken(int weaponItemId)
    {
        Weapongrp grp = weaponItemId > 0 && TablePacketServices.WeaponGrps != null
            ? TablePacketServices.WeaponGrps.GetWeapon(weaponItemId)
            : null;
        return ResolveWeaponItemSound(grp, WeaponSoundIndex.Swing, weaponItemId);
    }

    public static string ResolveWeaponShingToken(int weaponItemId)
    {
        Weapongrp grp = weaponItemId > 0 && TablePacketServices.WeaponGrps != null
            ? TablePacketServices.WeaponGrps.GetWeapon(weaponItemId)
            : null;
        return ResolveWeaponItemSound(grp, WeaponSoundIndex.Shing, weaponItemId);
    }

    static string ResolveWeaponItemSound(Weapongrp grp, WeaponSoundIndex index, int weaponItemIdForLog)
    {
        if (grp?.ItemSounds == null || grp.ItemSounds.Length == 0)
        {
            if (weaponItemIdForLog > 0)
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "CombatHitSound: missing weapongrp item_sound weaponItemId=" + weaponItemIdForLog);
            }

            return null;
        }

        int i = (int)index;
        if (i < 0 || i >= grp.ItemSounds.Length)
            return null;

        string token = grp.ItemSounds[i];
        return string.IsNullOrWhiteSpace(token) ? null : token;
    }

    public static int ResolveAttackerWeaponItemId(Entity attacker)
    {
        if (attacker == null)
            return 0;

        if (attacker.Gear?.EquippedRightHandWeapon != null)
            return attacker.Gear.EquippedRightHandWeapon.Id;

        if (attacker.Appearance != null && attacker.Appearance.RHand > 0)
            return attacker.Appearance.RHand;

        return 0;
    }

    public static int ResolveDefenderShieldItemId(Entity defender)
    {
        if (defender == null)
            return 0;

        Weapon shield = defender.Gear?.EquippedLeftHandShield;
        if (shield != null && shield.Id > 0)
            return shield.Id;

        if (defender.Appearance != null && defender.Appearance.LHand > 0)
        {
            int id = defender.Appearance.LHand;
            if (TablePacketServices.WeaponGrps != null)
            {
                Weapongrp grp = TablePacketServices.WeaponGrps.GetWeapon(id);
                if (grp != null && grp.WeaponType == WeaponType.shield)
                    return id;
            }
        }

        return 0;
    }

    public static string ResolveShieldBlockFmodEventPath(Entity defender) =>
        ResolveShieldBlockFmodEventPathFromData(
            ResolveDefenderShieldItemId(defender),
            TryGetShieldWeapongrp(defender));

    public static string ResolveShieldBlockFmodEventPathFromData(int shieldItemId, Weapongrp shieldGrp)
    {
        if (shieldItemId <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatShieldBlock: no equipped lhand shield item on defender");
            return null;
        }

        if (shieldGrp == null)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatShieldBlock: missing weapongrp row shieldItemId=" + shieldItemId);
            return null;
        }

        string token = ResolveWeaponItemSound(shieldGrp, WeaponSoundIndex.ImpactPrimary, shieldItemId);
        if (string.IsNullOrEmpty(token))
            token = ResolveWeaponItemSound(shieldGrp, WeaponSoundIndex.ImpactSecondary, shieldItemId);

        if (string.IsNullOrEmpty(token))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatShieldBlock: missing weapongrp item_sound[2]/item_sound[3] shieldItemId="
                + shieldItemId);
            return null;
        }

        if (!InterludeSoundTokenPath.TryFromDatToken(token, out string path))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatShieldBlock: unresolved token=\"" + token + "\" field=item_sound shieldItemId="
                + shieldItemId);
            return null;
        }

        if (InterludeSoundTokenPath.IsUiOrInterfaceEvent(path))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatShieldBlock: refused UI/interface path=\"" + path + "\" token=\"" + token
                + "\" shieldItemId=" + shieldItemId);
            return null;
        }

        return path;
    }

    static Weapongrp TryGetShieldWeapongrp(Entity defender)
    {
        int id = ResolveDefenderShieldItemId(defender);
        if (id <= 0 || TablePacketServices.WeaponGrps == null)
            return null;
        return TablePacketServices.WeaponGrps.GetWeapon(id);
    }
}