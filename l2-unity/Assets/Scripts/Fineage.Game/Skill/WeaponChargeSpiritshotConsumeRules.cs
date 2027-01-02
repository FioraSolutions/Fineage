using UnityEngine;

/// <summary>
/// Spiritshot charge presentation and spend on magic cast release.
/// Presentation (consume SFX/VFX): offensive/debuff magic only (negative skillgrp effect_point).
/// Charge spend (<see cref="Entity.IsSpiritshotCharged"/>): any magic cast the server consumes spirit on,
/// including buffs and heals; excludes potions, toggles, charge skills, and celebration packets.
/// </summary>
public static class WeaponChargeSpiritshotConsumeRules
{
    /// <summary>EditMode-only: last <see cref="CastPlaysSpiritshotConsumePresentationOnRelease"/> skill id.</summary>
    internal static int TestLastSkillId;
    /// <summary>EditMode-only: last presentation decision.</summary>
    internal static bool TestLastPresentationResult;
    /// <summary>EditMode-only: last <see cref="CastSpendsSpiritshotChargeOnRelease"/> decision.</summary>
    internal static bool TestLastSpendResult;

    /// <summary>Plays spiritshot weapon consume SFX/VFX on cast release (offensive/debuff magic only).</summary>
    public static bool CastPlaysSpiritshotConsumePresentationOnRelease(int skillId, int skillLevel = 1)
    {
        TestLastSkillId = skillId;
        if (!TryGetMagicSkillgrp(skillId, skillLevel, out Skillgrp grp))
            return false;

        bool plays = grp.EffectPoint < 0;
        TestLastPresentationResult = plays;
        return plays;
    }

    /// <summary>Clears client spiritshot charge on cast release when server magic would consume it (aCis-aligned).</summary>
    public static bool CastSpendsSpiritshotChargeOnRelease(int skillId, int skillLevel = 1)
    {
        TestLastSkillId = skillId;
        if (skillId <= 0)
        {
            TestLastSpendResult = false;
            return false;
        }

        if (MagicSkillUseKindCatalog.TryGetCharge(skillId, out _, out _, out _) ||
            MagicSkillUseKindCatalog.IsPotion(skillId) ||
            InterludePacketPresentationCatalog.TryResolveMagicSkillUse(skillId, out _))
        {
            TestLastSpendResult = false;
            return false;
        }

        if (!TryGetMagicSkillgrp(skillId, skillLevel, out Skillgrp grp))
            return false;

        if (grp.OperateType == SkillToggleRules.ToggleOperateType)
        {
            TestLastSpendResult = false;
            return false;
        }

        TestLastSpendResult = true;
        return true;
    }

    static bool TryGetMagicSkillgrp(int skillId, int skillLevel, out Skillgrp grp)
    {
        grp = null;
        if (skillId <= 0)
        {
            TestLastPresentationResult = false;
            TestLastSpendResult = false;
            return false;
        }

        grp = TablePacketServices.SkillGrps?.GetSkill(skillId, skillLevel);
        if (grp == null)
        {
            Debug.LogError(
                "[WeaponCharge] spiritshot consume gate: no skillgrp row skillId=" + skillId +
                " level=" + skillLevel + " (Data/Meta/Skillgrp_Interlude.txt)");
            TestLastPresentationResult = false;
            TestLastSpendResult = false;
            return false;
        }

        if (grp.IsMagic == 0)
        {
            TestLastPresentationResult = false;
            TestLastSpendResult = false;
            return false;
        }

        return true;
    }
}