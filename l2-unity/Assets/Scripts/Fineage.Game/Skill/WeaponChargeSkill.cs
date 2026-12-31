using System;

/// <summary>
/// Soulshot / spiritshot weapon charges (Interlude). Which MagicSkillUse skills are charges, and which shot family
/// they belong to, is decided once by <see cref="MagicSkillPresentation.Classify"/> from
/// <see cref="MagicSkillUseKindCatalog"/> and carried on <see cref="MagicSkillUseDto.Kind"/> / <see cref="MagicSkillUseDto.ChargeShot"/>.
/// This class only maps a resolved shot family (or a weapon grade) and never looks a skill id up in the catalog.
/// </summary>
public static class WeaponChargeSkill
{
    /// <summary>Interlude charge visual for <paramref name="user"/> / <paramref name="shot"/> (player weapon-shot table vs beast skill visuals).</summary>
    public static int EffectId(ShotUser user, WeaponChargeShot shot, int chargeSkillId)
    {
        if (user == ShotUser.Beast)
            return chargeSkillId;

        switch (shot)
        {
            case WeaponChargeShot.Soulshot:
                return (int)SpecialSkillType.SoulshotNg;
            case WeaponChargeShot.Spiritshot:
                return (int)SpecialSkillType.SpiritshotNg;
            case WeaponChargeShot.BlessedSpiritshot:
                return (int)SpecialSkillType.BlessedSpiritshotNg;
            default:
                throw new InvalidOperationException("[WeaponCharge] undefined shot family " + (int)shot);
        }
    }

    public static int SoulshotSkillIdForGrade(ItemGrade grade)
    {
        return MagicSkillUseKindCatalog.ChargeSkillId(ShotUser.Player, WeaponChargeShot.Soulshot, grade);
    }
}