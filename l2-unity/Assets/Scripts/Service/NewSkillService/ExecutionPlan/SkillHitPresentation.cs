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
/// Resolves <see cref="SkillHitPresentation"/> from skillgrp (magic vs physical), not caster type.
/// </summary>
public static class SkillHitPresentationResolver
{
    /// <summary>Local hero and remote players (player pawns with gear/weapongrp semantics).</summary>
    public static bool IsPlayerPawn(Entity caster) => caster is PlayerEntity || caster is UserEntity;

    public static SkillHitPresentation Resolve(Entity caster, int skillId, int skillLevel, out string reason)
    {
        if (caster == null)
            throw new System.ArgumentNullException(nameof(caster));

        Skillgrp grp = TablePacketServices.SkillGrps?.GetSkill(skillId, skillLevel);
        if (grp == null)
        {
            reason = "missing-skillgrp";
            if (IsPlayerPawn(caster))
            {
                Debug.LogError(
                    "[Skill] hit rows for skillId=" + skillId + " level=" + skillLevel +
                    " caster=" + (caster.Identity != null ? caster.Identity.Id : 0) +
                    ": no skillgrp row (Data/Meta/Skillgrp_Interlude.txt); presenting as spell rows");
            }

            return SkillHitPresentation.Spell;
        }

        return ResolveFromSkillgrp(grp, skillId, skillLevel, out reason);
    }

    /// <summary>Shared skillgrp rule: magic / cast-style combo → spell rows; is_magic 0 physical → weapon strike.</summary>
    public static SkillHitPresentation ResolveFromSkillgrp(Skillgrp grp, int skillId, int skillLevel, out string reason)
    {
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

        // Interlude cast_style 7 + no body swing combo: NPC ranged visual skills (e.g. 4573 Sonic Blaster), not melee contact rows.
        if (grp.CastStyle == 7 && !SetupDurationHelper.TryGetPlayableCombo(skillId, skillLevel, out _))
        {
            reason = "cast-style-7-visual-shot";
            return SkillHitPresentation.Spell;
        }

        if (HasAuthoredProjectileFlight(skillId, skillLevel))
        {
            reason = "authored-projectile";
            return SkillHitPresentation.Spell;
        }

        reason = "physical-swing-combo";
        return SkillHitPresentation.WeaponStrike;
    }

    /// <summary>
    /// Retail skill visual catalog: a flying shot (FlyingTime &gt; 0) or NSkillProjectile with Speed when FlyingTime is 0.
    /// Used for hit-row presentation on physical skills (e.g. Sonic Rage 345), not plan kind.
    /// </summary>
    public static bool HasAuthoredProjectileFlight(int skillId, int skillLevel)
    {
        if (SetupDurationHelper.ResolveMagicFlightTimeMs(skillId, skillLevel, selfCast: false) > 0f)
            return true;

        SkillVisualResolution resolution = SkillVisualRuntime.Catalog().Resolve(skillId, skillLevel, _ => true);
        if (resolution.Status == SkillVisualStatus.None || resolution.Status == SkillVisualStatus.Unresolved)
            return false;

        return SkillVisualRuntime.HasSpeedDerivedProjectileFlight(resolution);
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