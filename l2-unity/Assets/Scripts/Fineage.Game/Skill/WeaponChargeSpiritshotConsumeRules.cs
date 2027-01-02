using UnityEngine;

/// <summary>
/// Spiritshot charge presentation and spend on magic cast release.
/// Presentation (consume SFX/VFX): offensive/debuff magic only (negative skillgrp effect_point).
/// Charge spend (<see cref="Entity.IsSpiritshotCharged"/>): magic skills where the server applies spirit power
/// then clears the weapon charge (buffs/heals included). Server source of truth:
/// <c>aCis_382_LATEST_STABLE/aCis_gameserver/java/net/sf/l2j/gameserver/model/L2Skill.java</c>
/// — <c>useSpiritShot()</c> returns <c>isMagic()</c> (lines ~935–938); potions via <c>isPotion()</c> (~465–468).
/// After skill resolution, handlers call
/// <c>setChargedShot(SPIRITSHOT|BLESSED_SPIRITSHOT, skill.isStaticReuse())</c> when
/// <c>!skill.isPotion()</c> — e.g.
/// <c>handler/skillhandlers/Continuous.java</c> (~158–159, buffs) and
/// <c>handler/skillhandlers/Heal.java</c> (~77–78, heals). Client matches that gate (magic, not potion/toggle/charge).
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

    /// <summary>Clears client spiritshot charge on cast release when server magic would consume it (see class summary).</summary>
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