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
        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out _, out _))
            return MagicSkillUseKind.Charge;
        if (new System.Collections.Generic.HashSet<int> { 2031, 2011, 2244, 2245, 2246, 2247, 2278, 2279, 2280, 2281, 2282, 2283, 2284, 2285 }.Contains(skillId))
            return MagicSkillUseKind.Potion;
        if (InterludePacketPresentationCatalog.TryResolveMagicSkillUse(skillId, out _))
            return MagicSkillUseKind.Presentation;
        if (SkillToggleRules.IsToggle(skillId, skillLevel, grp))
            return MagicSkillUseKind.Toggle;
        return MagicSkillUseKind.Cast;
    }
}
