using System;
using UnityEngine;

/// <summary>
/// EffectManager / InterludeSfx playback for <see cref="WeaponChargeSkill"/> ids.
/// Sound and weapon FX are triggered together in one call (no delayed audio queue).
/// </summary>
public static class WeaponChargeSkillPlayback
{
    /// <summary>EditMode-only: last <see cref="PlayChargeImpactSound"/> skill id.</summary>
    internal static int TestLastImpactSkillId;
    /// <summary>Plays the charge of the shot family resolved for this <paramref name="dto"/>.</summary>
    public static int Play(EffectManager effects, Entity entity, MagicSkillUseDto dto)
    {
        if (dto == null)
            return 0;

        ShotUser user = dto.ChargeUser;
        WeaponChargeShot shot = dto.ChargeShot;
        int skillId = dto.SkillId;
        int effectId = WeaponChargeSkill.EffectId(user, shot, skillId);
        if (effects == null || entity == null)
            return effectId;

        if (!WeaponChargeAttach.TryResolve(entity, skillId, out Transform attach))
        {
            WeaponChargeAttach.LogAttachFailureOnce(effectId, entity, skillId);
            return effectId;
        }

        PlayChargeActivationSound(entity, user, shot, skillId, attach.position);
        effects.PlayEffect(effectId, attach);
        return effectId;
    }

    public static void PlayChargeActivationSound(Entity charger, ShotUser user, WeaponChargeShot shot, int skillId, Vector3 worldPos)
    {
        SkillCastSound.PlayWeaponChargeActivation(charger, user, shot, skillId, 1, worldPos);
    }

    public static void PlayChargeImpactSound(Entity charger, WeaponChargeShot shot, int skillId, Vector3 worldPos)
    {
        TestLastImpactSkillId = skillId;
        ShotUser user = ResolveChargeImpactUser(charger, shot, skillId);
        SkillCastSound.PlayWeaponChargeImpact(charger, user, shot, skillId, 1, worldPos);
    }

    static ShotUser ResolveChargeImpactUser(Entity charger, WeaponChargeShot shot, int skillId)
    {
        if (charger != null &&
            charger.ActiveWeaponChargeSkillId == skillId &&
            charger.ActiveWeaponChargeShot == shot)
            return charger.ActiveWeaponChargeUser;

        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out ShotUser catalogUser, out WeaponChargeShot catalogShot, out _))
        {
            if (catalogShot == shot)
                return catalogUser;
            Debug.LogError(
                "[WeaponCharge] charge impact skillId=" + skillId +
                " shot=" + shot +
                " catalog shot=" + catalogShot +
                " entity=" + (charger != null ? charger.name : "null"));
            throw new InvalidOperationException(
                "[WeaponCharge] charge impact shot mismatch skillId=" + skillId + " requested=" + shot);
        }

        Debug.LogError(
            "[WeaponCharge] charge impact skillId=" + skillId +
            " shot=" + shot +
            " has no catalog user (Data/Meta/interlude_magic_skill_use_kinds.json)");
        throw new InvalidOperationException(
            "[WeaponCharge] charge impact without catalog row skillId=" + skillId);
    }
}