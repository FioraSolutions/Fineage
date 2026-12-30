using System;
using UnityEngine;

public static partial class MagicSkillPresentation
{
    public const string SkillgrpDataPath = "StreamingAssets/Data/Meta/Skillgrp_Interlude.txt";

    /// <summary>
    /// Skill-flow step 6: the one classification of a MagicSkillUse. Its only game caller is
    /// <see cref="MagicSkillUseDto.InitFromNet"/>, which stores the result (<see cref="MagicSkillUseDto.Kind"/>,
    /// <see cref="MagicSkillUseDto.ChargeShot"/>, <see cref="MagicSkillUseDto.PresentationKind"/>); every consumer reads
    /// the DTO (pinned by an IL guard in MagicSkillUseKindEditModeTests). All inputs are data: weapon charges and potions
    /// from <see cref="MagicSkillUseKindCatalog"/> (Mobius item/skill data), celebrations from
    /// <see cref="InterludePacketPresentationCatalog"/>, toggles from the skill's skillgrp row (operate_type 3). A skill
    /// that is none of the catalog kinds needs its skillgrp row; without one it throws naming the skill, level and file.
    /// </summary>
    public static MagicSkillUseKind Classify(
        int skillId,
        int skillLevel,
        Skillgrp grp,
        out WeaponChargeShot? chargeShot,
        out ShotUser? chargeUser,
        out InterludePresentationKind presentation)
    {
        chargeShot = null;
        chargeUser = null;
        presentation = InterludePresentationKind.None;
        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out ShotUser user, out WeaponChargeShot shot, out _))
        {
            chargeShot = shot;
            chargeUser = user;
            return MagicSkillUseKind.Charge;
        }
        if (MagicSkillUseKindCatalog.IsPotion(skillId))
            return MagicSkillUseKind.Potion;
        if (InterludePacketPresentationCatalog.TryResolveMagicSkillUse(skillId, out InterludePresentationKind kind))
        {
            presentation = kind;
            return MagicSkillUseKind.Presentation;
        }
        if (grp == null)
            throw new InvalidOperationException(
                "[MagicSkillUse] skillId=" + skillId + " level=" + skillLevel +
                " is not a charge, potion or celebration and has no skillgrp row in " + SkillgrpDataPath +
                ", so it cannot be classified as a toggle or a cast");
        return grp.OperateType == SkillToggleRules.ToggleOperateType ? MagicSkillUseKind.Toggle : MagicSkillUseKind.Cast;
    }
}
