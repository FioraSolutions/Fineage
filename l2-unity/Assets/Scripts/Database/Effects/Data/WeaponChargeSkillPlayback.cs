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
    /// <summary>EditMode-only: times activation cast SFX ran.</summary>
    internal static int TestActivationPlayCount;
    /// <summary>EditMode-only: phase of the last impact SFX request.</summary>
    internal static WeaponChargeAudioPhase TestLastImpactPhase;
    /// <summary>Plays the charge of the shot family resolved for this <paramref name="dto"/>.</summary>
    public static int Play(EffectManager effects, Entity entity, MagicSkillUseDto dto, bool playActivationPresentation = true)
    {
        if (dto == null)
            return 0;

        ShotUser user = dto.ChargeUser;
        WeaponChargeShot shot = dto.ChargeShot;
        int skillId = dto.SkillId;
        int effectId = WeaponChargeSkill.EffectId(user, shot, skillId);
        if (entity == null)
            return effectId;

        bool hasAttach = WeaponChargeAttach.TryResolve(entity, skillId, out Transform attach);
        if (!hasAttach)
            WeaponChargeAttach.LogAttachFailureOnce(effectId, entity, skillId);

        if (playActivationPresentation)
        {
            Vector3 audioPos = hasAttach ? attach.position : entity.transform.position;
            PlayChargeSound(entity, user, shot, skillId, audioPos, WeaponChargeAudioPhase.Activation);
            if (hasAttach && effects != null)
                effects.PlayEffect(effectId, attach);
        }

        return effectId;
    }

    public static void PlayChargeSound(
        Entity charger,
        ShotUser user,
        WeaponChargeShot shot,
        int skillId,
        Vector3 worldPos,
        WeaponChargeAudioPhase phase)
    {
        switch (phase)
        {
            case WeaponChargeAudioPhase.Activation:
                TestActivationPlayCount++;
                SkillCastSound.PlayWeaponChargeActivation(charger, user, shot, skillId, 1, worldPos);
                return;
            case WeaponChargeAudioPhase.MeleeImpactConsume:
            case WeaponChargeAudioPhase.MagicSpiritConsume:
                TestLastImpactSkillId = skillId;
                TestLastImpactPhase = phase;
                SkillCastSound.PlayWeaponChargeImpact(charger, user, shot, skillId, 1, worldPos);
                return;
            default:
                throw new InvalidOperationException("[WeaponCharge] undefined audio phase " + (int)phase);
        }
    }

    public static void PlayChargeImpactSound(
        Entity charger,
        WeaponChargeShot shot,
        int skillId,
        Vector3 worldPos,
        WeaponChargeAudioPhase phase)
    {
        if (phase == WeaponChargeAudioPhase.Activation)
            throw new InvalidOperationException("[WeaponCharge] activation phase cannot play impact sound skillId=" + skillId);
        if (!TryResolveChargeImpactUser(charger, shot, skillId, out ShotUser user))
            return;
        PlayChargeSound(charger, user, shot, skillId, worldPos, phase);
    }

    static bool TryResolveChargeImpactUser(Entity charger, WeaponChargeShot shot, int skillId, out ShotUser user)
    {
        user = default;
        switch (shot)
        {
            case WeaponChargeShot.Soulshot:
            case WeaponChargeShot.Spiritshot:
            case WeaponChargeShot.BlessedSpiritshot:
                break;
            default:
                Debug.LogError(
                    "[WeaponCharge] charge impact undefined shot family=" + (int)shot +
                    " skillId=" + skillId +
                    " charger=" + (charger != null ? charger.name : "null"));
                return false;
        }

        if (charger == null)
        {
            Debug.LogError("[WeaponCharge] charge impact without charger skillId=" + skillId + " shot=" + shot);
            return false;
        }

        if (charger.ActiveWeaponChargeUser == ShotUser.Beast)
        {
            user = ShotUser.Beast;
            return true;
        }

        if (charger.ActiveWeaponChargeSkillId == skillId && charger.ActiveWeaponChargeShot == shot)
        {
            user = charger.ActiveWeaponChargeUser;
            return true;
        }

        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out ShotUser catalogUser, out WeaponChargeShot catalogShot, out _))
        {
            if (catalogShot != shot)
            {
                Debug.LogError(
                    "[WeaponCharge] charge impact catalog shot mismatch skillId=" + skillId +
                    " expected=" + shot + " catalog=" + catalogShot + " charger=" + charger.name);
                return false;
            }

            user = catalogUser;
            return true;
        }

        Debug.LogError(
            "[WeaponCharge] charge impact cannot resolve ShotUser for " + charger.name +
            " skillId=" + skillId + " shot=" + shot +
            " (no ActiveWeaponCharge* and no charge row in interlude_magic_skill_use_kinds.json)");
        return false;
    }
}