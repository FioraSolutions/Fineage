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
    public static int Apply(Entity entity, MagicSkillUseDto dto)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));
        if (dto.Kind != MagicSkillUseKind.Charge)
            throw new InvalidOperationException(
                "[WeaponCharge] MagicSkillUse skillId=" + dto.SkillId + " is " + dto.Kind + ", not a weapon charge");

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
        return WeaponChargeSkillPlayback.Play(ControllerPacketServices.Effects, entity, dto);
    }
}
