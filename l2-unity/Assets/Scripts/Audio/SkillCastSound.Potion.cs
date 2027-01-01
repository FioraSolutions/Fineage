using UnityEngine;

public static partial class SkillCastSound
{
    /// <summary>Interlude potion / scroll item skills: skillsoundgrp cast at MagicSkillUse (instant use, no cast ledger).</summary>
    public static void PlayPotionUse(Entity caster, MagicSkillUseDto dto)
    {
        if (caster == null || dto == null)
            return;

        EnsureGrpLoaded();
        int casterId = RequirePotionCasterId(caster);
        int skillId = dto.SkillId;
        int skillLevel = dto.SkillLvl;
        Vector3 worldPos = caster.transform.position;
        bool listener = IsPotionLocalListener(caster);

        if (!TryGetRow(skillId, skillLevel, out SkillSoundRow row))
        {
            Debug.LogError(
                "[PotionUse] SkillSoundGrp missing skillId=" + skillId +
                " level=" + skillLevel +
                " (Resources/" + GrpResource + ".json)");
            return;
        }

        if (string.IsNullOrEmpty(row.Cast))
        {
            Debug.LogError(
                "[PotionUse] SkillSoundGrp empty cast skillId=" + skillId +
                " level=" + skillLevel +
                " (Resources/" + GrpResource + ".json)");
            return;
        }

        PlayCue(row.CastCue, "cast", skillId, casterId, worldPos, listener, asCast: true);
    }

    static int RequirePotionCasterId(Entity caster)
    {
        if (caster.Identity == null || caster.Identity.Id <= 0)
        {
            Debug.LogError("[PotionUse] potion SFX without a caster entity id.");
            return 0;
        }

        return caster.Identity.Id;
    }

    static bool IsPotionLocalListener(Entity caster)
    {
        Entity hero = DomainPacketServices.LocalPlayer;
        if (hero == null)
            return false;
        if (caster == hero)
            return true;
        if (caster.Identity != null && caster.Identity.Owned)
            return true;
        return false;
    }
}