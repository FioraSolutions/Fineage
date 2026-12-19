using System.Collections.Generic;

/// <summary>
/// Builds <see cref="CombatStyleProfile"/> from weapongrp / weapon type at the equip boundary only.
/// </summary>
public static class CombatStyleProfileResolver
{
    static readonly HashSet<int> LoggedMissingGrp = new HashSet<int>();

    public static CombatStyleProfile Resolve(Weapongrp grp, int weaponItemId)
    {
        if (grp == null)
        {
            LogMissingWeapongrp(weaponItemId);
            return CombatStyleProfile.Unresolved;
        }

        return ResolveInternal(grp.WeaponType, weaponItemId);
    }

    public static CombatStyleProfile ResolveBareHand() => CombatStyleProfile.BareHand;

    /// <summary>
    /// Locomotion / combat suffix from paperdoll priority: right weapon, left-hand weapon, left shield, bare hand.
    /// Matches <see cref="LineageWarriorBodyWeapon.EquippedWeapon"/>.
    /// </summary>
    public static CombatStyleProfile ResolveEquippedPaperdoll(Weapon rightHand, Weapon leftHandWeapon, Weapon leftShield)
    {
        if (rightHand != null)
            return Resolve(rightHand.Weapongrp, rightHand.Id);
        if (leftHandWeapon != null)
            return Resolve(leftHandWeapon.Weapongrp, leftHandWeapon.Id);
        if (leftShield != null)
            return Resolve(leftShield.Weapongrp, leftShield.Id);
        return ResolveBareHand();
    }

    public static CombatStyleProfile ResolveForWeaponType(WeaponType weaponType, int weaponItemId = 0)
    {
        if (weaponType == WeaponType.none)
            return CombatStyleProfile.BareHand;

        return ResolveInternal(weaponType, weaponItemId);
    }

    static CombatStyleProfile ResolveInternal(WeaponType weaponType, int weaponItemId)
    {
        string suffix = WeaponTypeParser.GetWeaponAnim(weaponType);
        if (string.IsNullOrEmpty(suffix))
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatStyleProfile: empty AnimSuffix for weaponItemId=" + weaponItemId +
                " weaponType=" + weaponType);
            return CombatStyleProfile.Unresolved;
        }

        int range = WeaponTypeParser.WeaponRange(weaponType);
        bool isRanged = weaponType == WeaponType.bow;
        bool isDual = suffix == "dual";

        return new CombatStyleProfile(
            suffix,
            range,
            isRanged,
            isDual,
            isResolved: true);
    }

    public static void LogMissingWeapongrp(int weaponItemId)
    {
        if (weaponItemId <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "CombatStyleProfile: missing Weapongrp (weaponItemId=" + weaponItemId + ")");
            return;
        }

        lock (LoggedMissingGrp)
        {
            if (!LoggedMissingGrp.Add(weaponItemId))
                return;
        }

        FineageLog.Error(
            FineageLogCategory.World,
            "CombatStyleProfile: missing Weapongrp for weaponItemId=" + weaponItemId +
            " — check Weapongrp table / item id");
    }
}