using System;
using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>Interlude weapon charge: skillsoundgrp cast at MagicSkillUse (charge on weapon). Takes the shot family
    /// <see cref="MagicSkillPresentation.Classify"/> resolved, so a non-charge cannot reach it; an undefined family throws.
    /// A charge skill without its skillsoundgrp row or cast token throws (Data/SkillSoundGrp.json).</summary>
    public static void PlayWeaponChargeActivation(WeaponChargeShot chargeShot, int skillId, int skillLevel, Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(chargeShot);
        EnsureGrpLoaded();
        int casterId = LocalHeroCasterId();
        if (casterId <= 0)
            throw new InvalidOperationException("[WeaponCharge] local hero caster id missing for cast SFX.");

        SkillSoundRow row = RequireChargeRow(skillId, skillLevel);
        if (string.IsNullOrEmpty(row.Cast))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp empty cast skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");

        PlayCue(row.CastCue, "cast", skillId, casterId, worldPos, true, asCast: true);
    }

    /// <summary>Interlude weapon charge: skillsoundgrp shot when the charged hit lands (AttackShot consume). Takes the shot
    /// family, so a non-charge cannot reach it; an undefined family throws. A charge skill without its skillsoundgrp row or
    /// shot token throws (Data/SkillSoundGrp.json).</summary>
    public static void PlayWeaponChargeImpact(WeaponChargeShot chargeShot, int skillId, int skillLevel, Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(chargeShot);
        EnsureGrpLoaded();
        int casterId = LocalHeroCasterId();
        if (casterId <= 0)
            throw new InvalidOperationException("[WeaponCharge] local hero caster id missing for shot SFX.");

        SkillSoundRow row = RequireChargeRow(skillId, skillLevel);
        if (string.IsNullOrEmpty(row.Shot))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp empty shot skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");

        PlayCue(row.ShotCue, "shot", skillId, casterId, worldPos, true, asCast: false);
    }

    static SkillSoundRow RequireChargeRow(int skillId, int skillLevel)
    {
        if (!TryGetRow(skillId, skillLevel, out SkillSoundRow row))
            throw new InvalidOperationException(
                "[WeaponCharge] SkillSoundGrp missing skillId=" + skillId + " level=" + skillLevel + " (Resources/" + GrpResource + ".json)");
        return row;
    }
}
