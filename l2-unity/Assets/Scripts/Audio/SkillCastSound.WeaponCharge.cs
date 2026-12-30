using System;
using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>Interlude weapon charge: skillsoundgrp cast at MagicSkillUse (charge on weapon). Takes the shot family
    /// <see cref="MagicSkillPresentation.Classify"/> resolved, so a non-charge cannot reach it; an undefined family throws.
    /// A charge skill without its skillsoundgrp row or cast token throws (Data/SkillSoundGrp.json).</summary>
    public static void PlayWeaponChargeActivation(
        Entity charger,
        ShotUser user,
        WeaponChargeShot chargeShot,
        int skillId,
        int skillLevel,
        Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(user, chargeShot, skillId);
        EnsureGrpLoaded();
        int casterId = RequireChargerId(charger);
        bool listener = IsLocalListener(charger);

        SkillSoundRow row = RequireChargeRow(skillId, skillLevel);
        if (string.IsNullOrEmpty(row.Cast))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp empty cast skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");

        PlayCue(row.CastCue, "cast", skillId, casterId, worldPos, listener, asCast: true);
    }

    /// <summary>Interlude weapon charge: skillsoundgrp shot when the charged hit lands (AttackShot consume). Takes the shot
    /// family, so a non-charge cannot reach it; an undefined family throws. A charge skill without its skillsoundgrp row or
    /// shot token throws (Data/SkillSoundGrp.json).</summary>
    public static void PlayWeaponChargeImpact(
        Entity charger,
        ShotUser user,
        WeaponChargeShot chargeShot,
        int skillId,
        int skillLevel,
        Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(user, chargeShot, skillId);
        EnsureGrpLoaded();
        int casterId = RequireChargerId(charger);
        bool listener = IsLocalListener(charger);

        SkillSoundRow row = RequireChargeRow(skillId, skillLevel);
        if (string.IsNullOrEmpty(row.Shot))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp empty shot skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");

        PlayCue(row.ShotCue, "shot", skillId, casterId, worldPos, listener, asCast: false);
    }

    static int RequireChargerId(Entity charger)
    {
        if (charger == null || charger.Identity == null || charger.Identity.Id <= 0)
            throw new InvalidOperationException("[WeaponCharge] charge SFX without a charger entity id.");
        return charger.Identity.Id;
    }

    static bool IsLocalListener(Entity charger)
    {
        Entity hero = DomainPacketServices.LocalPlayer;
        if (hero == null)
            return false;
        if (charger == hero)
            return true;
        if (charger.Identity != null && hero.Identity != null && charger.Identity.Owned != 0)
            return charger.Identity.Owned == hero.Identity.Id;
        return false;
    }

    static SkillSoundRow RequireChargeRow(int skillId, int skillLevel)
    {
        if (!TryGetRow(skillId, skillLevel, out SkillSoundRow row))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp missing skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");
        return row;
    }
}