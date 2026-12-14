using UnityEngine;

public static partial class MagicSkillPresentation
{
    /// <summary>
    /// Skill-flow step 6: the one classification of a MagicSkillUse, made once when the packet becomes a
    /// <see cref="MagicSkillUseDto"/> (<see cref="MagicSkillUseDto.Kind"/>); every consumer branches on that value.
    /// All inputs are data: weapon charges and potions from <see cref="MagicSkillUseKindCatalog"/> (Mobius item/skill data),
    /// celebrations from <see cref="InterludePacketPresentationCatalog"/>, toggles from skillgrp operate_type 3.
    /// </summary>
    public static MagicSkillUseKind Classify(int skillId, int skillLevel, Skillgrp grp)
    {
        return Classify(skillId, skillLevel, grp, out _);
    }

    /// <summary>
    /// The same one classification; for a charge it also hands out the shot family (<paramref name="chargeShot"/>) read
    /// from the catalog in the same lookup, so no consumer reads the catalog again by skillId.
    /// </summary>
    public static MagicSkillUseKind Classify(int skillId, int skillLevel, Skillgrp grp, out WeaponChargeShot? chargeShot)
    {
        chargeShot = null;
        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out WeaponChargeShot shot, out _))
        {
            chargeShot = shot;
            return MagicSkillUseKind.Charge;
        }
        if (MagicSkillUseKindCatalog.IsPotion(skillId))
            return MagicSkillUseKind.Potion;
        if (InterludePacketPresentationCatalog.TryResolveMagicSkillUse(skillId, out _))
            return MagicSkillUseKind.Presentation;
        if (SkillToggleRules.IsToggle(skillId, skillLevel, grp))
            return MagicSkillUseKind.Toggle;
        return MagicSkillUseKind.Cast;
    }
}
