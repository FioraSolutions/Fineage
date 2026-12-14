using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>Interlude weapon charge: skillsoundgrp cast at MagicSkillUse (charge on weapon). Takes the shot family
    /// <see cref="MagicSkillPresentation.Classify"/> resolved, so a non-charge cannot reach it; an undefined family throws.</summary>
    public static void PlayWeaponChargeActivation(WeaponChargeShot chargeShot, int skillId, int skillLevel, Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(chargeShot);
        EnsureGrpLoaded();
        InterludeSfx.PlaceAtCaster(worldPos, true);

        if (!TryGetRow(skillId, skillLevel > 0 ? skillLevel : 1, out SkillSoundRow row))
        {
            Debug.LogError("[WeaponCharge] SkillSoundGrp missing skillId=" + skillId + " level=" + skillLevel);
            return;
        }

        if (string.IsNullOrEmpty(row.Cast))
        {
            Debug.LogError("[WeaponCharge] SkillSoundGrp empty cast skillId=" + skillId + " level=" + skillLevel);
            return;
        }

        PlayCue(row.CastCue, "cast", skillId, worldPos, true, asCast: true);
    }

    /// <summary>Interlude weapon charge: skillsoundgrp shot when the charged hit lands (AttackShot consume). Takes the shot
    /// family, so a non-charge cannot reach it; an undefined family throws.</summary>
    public static void PlayWeaponChargeImpact(WeaponChargeShot chargeShot, int skillId, int skillLevel, Vector3 worldPos)
    {
        WeaponChargeSkill.EffectId(chargeShot);
        EnsureGrpLoaded();
        InterludeSfx.PlaceAtCaster(worldPos, true);

        if (!TryGetRow(skillId, skillLevel > 0 ? skillLevel : 1, out SkillSoundRow row))
        {
            Debug.LogError("[WeaponCharge] SkillSoundGrp missing skillId=" + skillId + " level=" + skillLevel);
            return;
        }

        if (string.IsNullOrEmpty(row.Shot))
        {
            Debug.LogError("[WeaponCharge] SkillSoundGrp empty shot skillId=" + skillId + " level=" + skillLevel);
            return;
        }

        PlayCue(row.ShotCue, "shot", skillId, worldPos, true, asCast: true);
    }
}