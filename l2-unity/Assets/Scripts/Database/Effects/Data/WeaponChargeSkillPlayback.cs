using UnityEngine;

/// <summary>
/// EffectManager / InterludeSfx playback for <see cref="WeaponChargeSkill"/> ids.
/// Sound and weapon FX are triggered together in one call (no delayed audio queue).
/// </summary>
public static class WeaponChargeSkillPlayback
{
    /// <summary>Plays the charge of the shot family <paramref name="chargeShot"/> that Classify resolved for this skill;
    /// returns the weapon effect id of that family.</summary>
    public static int Play(EffectManager effects, int skillId, WeaponChargeShot chargeShot, Transform weapon, Transform fallback)
    {
        int effectId = WeaponChargeSkill.EffectId(chargeShot);
        Transform target = weapon != null ? weapon : fallback;
        if (effects == null || target == null)
            return effectId;

        // Interlude: charge SFX (cast) starts with the weapon glow — shot plays on AttackShot consume.
        PlayChargeActivationSound(chargeShot, skillId, target.position);
        effects.PlayEffect(effectId, target);
        return effectId;
    }

    public static void PlayChargeActivationSound(WeaponChargeShot chargeShot, int skillId, Vector3 worldPos)
    {
        SkillCastSound.PlayWeaponChargeActivation(chargeShot, skillId, 1, worldPos);
    }

    public static void PlayChargeImpactSound(WeaponChargeShot chargeShot, int skillId, Vector3 worldPos)
    {
        SkillCastSound.PlayWeaponChargeImpact(chargeShot, skillId, 1, worldPos);
    }
}