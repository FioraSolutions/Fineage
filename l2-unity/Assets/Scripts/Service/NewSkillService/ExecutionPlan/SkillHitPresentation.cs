using UnityEngine;

/// <summary>
/// How MagicSkillLaunched hit rows are presented: weapon strike (attacker impact FX / weapon sounds) vs spell rows.
/// Separate from <see cref="SkillDeliveryShape"/> (timing only). FIN-476.
/// </summary>
public enum SkillHitPresentation
{
    Spell,
    WeaponStrike,
}

/// <summary>
/// Resolves <see cref="SkillHitPresentation"/> from caster type and skillgrp; used by gated and fallback row delivery.
/// </summary>
public static class SkillHitPresentationResolver
{
    /// <summary>Local hero and remote players are the only casters that can weapon-strike with skill rows.</summary>
    public static bool IsPlayerPawn(Entity caster) => caster is PlayerEntity || caster is UserEntity;

    public static SkillHitPresentation Resolve(Entity caster, int skillId, int skillLevel, out string reason)
    {
        if (caster == null)
            throw new System.ArgumentNullException(nameof(caster));

        if (!IsPlayerPawn(caster))
        {
            reason = "creature-caster";
            return SkillHitPresentation.Spell;
        }

        Skillgrp grp = TablePacketServices.SkillGrps?.GetSkill(skillId, skillLevel);
        if (grp == null)
        {
            reason = "missing-skillgrp";
            Debug.LogError(
                "[Skill] hit rows for skillId=" + skillId + " level=" + skillLevel +
                " caster=" + (caster.Identity != null ? caster.Identity.Id : 0) +
                ": no skillgrp row (Data/Meta/Skillgrp_Interlude.txt); presenting as spell rows");
            return SkillHitPresentation.Spell;
        }

        if (grp.IsMagic != 0)
        {
            reason = "is-magic-" + grp.IsMagic;
            return SkillHitPresentation.Spell;
        }

        if (SetupDurationHelper.IsCastStyleCombo(skillId, skillLevel))
        {
            reason = "cast-style-combo";
            return SkillHitPresentation.Spell;
        }

        reason = "physical-swing-combo";
        return SkillHitPresentation.WeaponStrike;
    }

    /// <summary>
    /// Player pawn presentation matches <see cref="SkillExecutionPlanResolver.PlayerCastKindOf"/> for damage skills
    /// (is_magic 0/1 and cast-style; deliberate exception: is_magic 3 songs are Spell here but Physical in plan kind).
    /// </summary>
    public static SkillHitPresentation ResolveForPlayerCastKind(MagicSkillUseDto magic)
    {
        if (magic == null)
            throw new System.ArgumentNullException(nameof(magic));
        return SkillExecutionPlanResolver.PlayerCastKindOf(magic) == SkillPlanKind.Magic
            ? SkillHitPresentation.Spell
            : SkillHitPresentation.WeaponStrike;
    }
}