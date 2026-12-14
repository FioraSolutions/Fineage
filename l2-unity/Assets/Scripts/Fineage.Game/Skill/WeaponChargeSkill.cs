using System;

/// <summary>
/// Soulshot / spiritshot weapon charges (Interlude). Which MagicSkillUse skills are charges, and which shot family
/// they belong to, is decided once by <see cref="MagicSkillPresentation.Classify"/> from
/// <see cref="MagicSkillUseKindCatalog"/> and carried on <see cref="MagicSkillUseDto.Kind"/> / <see cref="MagicSkillUseDto.ChargeShot"/>.
/// This class only maps a resolved shot family (or a weapon grade) and never looks a skill id up in the catalog.
/// </summary>
public static class WeaponChargeSkill
{
    /// <summary>The weapon glow of a shot family; an undefined value throws.</summary>
    public static int EffectId(WeaponChargeShot shot)
    {
        switch (shot)
        {
            case WeaponChargeShot.Soulshot:
                return (int)SpecialSkillType.SoulshotNg;
            case WeaponChargeShot.Spiritshot:
            case WeaponChargeShot.BlessedSpiritshot:
                return (int)SpecialSkillType.SpiritshotNg;
            default:
                throw new InvalidOperationException("[WeaponCharge] undefined shot family " + (int)shot);
        }
    }

    public static int SoulshotSkillIdForGrade(ItemGrade grade)
    {
        return MagicSkillUseKindCatalog.ChargeSkillId(WeaponChargeShot.Soulshot, grade);
    }
}
