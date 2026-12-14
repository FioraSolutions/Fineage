/// <summary>
/// Soulshot / spiritshot weapon charges (Interlude). Which MagicSkillUse skills are charges, and which shot family
/// they belong to, is decided once by <see cref="MagicSkillPresentation.Classify"/> from
/// <see cref="MagicSkillUseKindCatalog"/> and carried on <see cref="MagicSkillUseDto.Kind"/> / <see cref="MagicSkillUseDto.ChargeShot"/>.
/// This class only maps a resolved shot family (or a weapon grade) and never looks a skill id up in the catalog.
/// </summary>
public static class WeaponChargeSkill
{
    public static int EffectId(WeaponChargeShot? chargeShot)
    {
        if (chargeShot == null)
            return 0;
        return chargeShot == WeaponChargeShot.Soulshot
            ? (int)SpecialSkillType.SoulshotNg
            : (int)SpecialSkillType.SpiritshotNg;
    }

    public static int SoulshotSkillIdForGrade(ItemGrade grade)
    {
        return MagicSkillUseKindCatalog.ChargeSkillId(WeaponChargeShot.Soulshot, grade);
    }
}
