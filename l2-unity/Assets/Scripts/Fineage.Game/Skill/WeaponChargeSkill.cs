using UnityEngine;

/// <summary>
/// Soulshot / spiritshot weapon charges (Interlude). Which MagicSkillUse skills are charges is data:
/// <see cref="MagicSkillUseKindCatalog"/> (generated from the backend's Mobius skill table).
/// </summary>
public static class WeaponChargeSkill
{
    public static bool IsCharge(int skillId)
    {
        return MagicSkillUseKindCatalog.TryGetCharge(skillId, out _, out _);
    }

    public static bool IsSpirit(int skillId)
    {
        return MagicSkillUseKindCatalog.TryGetCharge(skillId, out WeaponChargeShot shot, out _)
            && shot != WeaponChargeShot.Soulshot;
    }

    public static bool IsSoul(int skillId)
    {
        return MagicSkillUseKindCatalog.TryGetCharge(skillId, out WeaponChargeShot shot, out _)
            && shot == WeaponChargeShot.Soulshot;
    }

    public static int EffectId(int skillId)
    {
        if (IsSoul(skillId))
            return (int)SpecialSkillType.SoulshotNg;
        if (IsSpirit(skillId))
            return (int)SpecialSkillType.SpiritshotNg;
        return 0;
    }

    public static int SoulshotSkillIdForGrade(ItemGrade grade)
    {
        return MagicSkillUseKindCatalog.ChargeSkillId(WeaponChargeShot.Soulshot, grade);
    }
}
