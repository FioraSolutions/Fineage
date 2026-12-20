/// <summary>Interlude soul/spirit shot INI section keys from equipped gear (boundary resolver).</summary>
public static class WeaponShotSectionResolver
{
    public static string Resolve(CombatStyleProfile style, WeaponType right, WeaponType left)
    {
        if (style.IsResolved && style.IsRanged)
            return "BOW";

        if (left == WeaponType.shield || left == WeaponType.arrow)
            left = WeaponType.none;

        if (right == WeaponType.mbook || left == WeaponType.mbook)
            return "BOOK";
        if (right == WeaponType.dagger || left == WeaponType.dagger)
            return "THROW";
        // Retail Pawn.WeaponType WT_DUALFIST (weapongrp handness 7) → weapon_shot.int [DUALFIST], not [DUAL].
        // Dualfist items still use the "dual" locomotion suffix (CombatStyleProfile.IsDualAnimSuffix), so this
        // must run before that branch (Engine.u/Pawn.uc:30-39; weapon_shot.int:74-78 vs 104-108).
        if (right == WeaponType.dualfist || left == WeaponType.dualfist)
            return "DUALFIST";
        // WT_DUAL (handness 3 dual swords and starter fist placeholders) share the dual swing set.
        if (style.IsResolved && style.IsDualAnimSuffix)
            return "DUAL";
        if (IsBare(right) && IsBare(left))
            return "HAND";
        if (right == WeaponType.bigword || right == WeaponType.bigblunt ||
            left == WeaponType.bigword || left == WeaponType.bigblunt)
            return "2HS";
        if (right == WeaponType.pole || right == WeaponType.staff ||
            left == WeaponType.pole || left == WeaponType.staff)
            return "POLE";

        if (!style.IsResolved)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "WeaponShotSection: unresolved CombatStyleProfile; defaulting to 1HS. right=" + right +
                " left=" + left);
        }

        return "1HS";
    }

    static bool IsBare(WeaponType type) =>
        type == WeaponType.none || type == WeaponType.hand;
}