using System;
using UnityEngine;

/// <summary>
/// The one weapon-charge state change of a MagicSkillUse charge (soulshot / spiritshot / blessed spiritshot), for every
/// consumer: other players and NPCs (<see cref="EntityActionSkill.TryApplyWeaponCharge"/>), the hero's presentation and
/// the hero's physical-skills intention. Driven only by <see cref="MagicSkillUseDto.ChargeShot"/>, which
/// <see cref="MagicSkillPresentation.Classify"/> resolved once from the catalog: a soulshot charges the melee hit
/// (IsSoulshotCharged), a spiritshot or blessed spiritshot charges the next magic (IsSpiritshotCharged); one charge
/// replaces the other. Returns the weapon effect id it played (<see cref="WeaponChargeSkill.EffectId"/>).
/// </summary>
public static class WeaponChargeApply
{
    public static int Apply(Entity entity, MagicSkillUseDto dto) =>
        Apply(entity, dto, playActivationPresentation: true);

    /// <summary>Replay of a deferred charge after spawn: may apply state without activation SFX/VFX.</summary>
    public static bool TryApplyDeferred(Entity entity, MagicSkillUseDto dto, int elapsedMs)
    {
        if (entity == null || dto == null || dto.Kind != MagicSkillUseKind.Charge)
            return false;
        if (ShouldDropStaleDeferred(entity, dto, elapsedMs))
            return false;
        bool playActivation = elapsedMs < WeaponChargeDeferRules.LateActivationThresholdMs;
        Apply(entity, dto, playActivation);
        return true;
    }

    public static int Apply(Entity entity, MagicSkillUseDto dto, bool playActivationPresentation)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));
        if (dto.Kind != MagicSkillUseKind.Charge)
            throw new InvalidOperationException(
                "[WeaponCharge] MagicSkillUse skillId=" + dto.SkillId + " is " + dto.Kind + ", not a weapon charge");

        ApplyChargeFlags(entity, dto);
        return WeaponChargeSkillPlayback.Play(ControllerPacketServices.Effects, entity, dto, playActivationPresentation);
    }

    static void ApplyChargeFlags(Entity entity, MagicSkillUseDto dto)
    {
        WeaponChargeShot shot = dto.ChargeShot;
        switch (shot)
        {
            case WeaponChargeShot.Soulshot:
                entity.IsSoulshotCharged = true;
                entity.IsSpiritshotCharged = false;
                break;
            case WeaponChargeShot.Spiritshot:
            case WeaponChargeShot.BlessedSpiritshot:
                entity.IsSpiritshotCharged = true;
                entity.IsSoulshotCharged = false;
                break;
            default:
                throw new InvalidOperationException(
                    "[WeaponCharge] MagicSkillUse skillId=" + dto.SkillId + " has undefined shot family " + (int)shot);
        }

        entity.ActiveWeaponChargeSkillId = dto.SkillId;
        entity.ActiveWeaponChargeShot = shot;
        entity.ActiveWeaponChargeUser = dto.ChargeUser;
    }

    static bool ShouldDropStaleDeferred(Entity entity, MagicSkillUseDto dto, int elapsedMs)
    {
        if (elapsedMs < WeaponChargeDeferRules.StaleDropMs)
            return false;
        return !ChargeFlagsMatchDto(entity, dto);
    }

    static bool ChargeFlagsMatchDto(Entity entity, MagicSkillUseDto dto)
    {
        switch (dto.ChargeShot)
        {
            case WeaponChargeShot.Soulshot:
                return entity.IsSoulshotCharged;
            case WeaponChargeShot.Spiritshot:
            case WeaponChargeShot.BlessedSpiritshot:
                return entity.IsSpiritshotCharged;
            default:
                return false;
        }
    }
}
