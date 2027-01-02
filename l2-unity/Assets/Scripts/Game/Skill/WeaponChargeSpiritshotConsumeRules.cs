using UnityEngine;

/// <summary>
/// When a spiritshot-charged cast should play consume VFX/SFX and clear <see cref="Entity.IsSpiritshotCharged"/> on release.
/// Interlude retail: only offensive/debuff magic spends the weapon charge; buffs/heals keep it (positive skillgrp effect_point).
/// Mobius CT0 Interlude: <c>Skill.isBad()</c> is <c>effectPoint &lt; 0</c> (hate/aggro), aligned with skills that benefit from spiritshot power.
/// </summary>
public static class WeaponChargeSpiritshotConsumeRules
{
    /// <summary>EditMode-only: last <see cref="CastConsumesSpiritshotOnRelease"/> skill id.</summary>
    internal static int TestLastSkillId;
    /// <summary>EditMode-only: last decision.</summary>
    internal static bool TestLastResult;

    public static bool CastConsumesSpiritshotOnRelease(int skillId, int skillLevel = 1)
    {
        TestLastSkillId = skillId;
        if (skillId <= 0)
        {
            TestLastResult = false;
            return false;
        }

        Skillgrp grp = TablePacketServices.SkillGrps?.GetSkill(skillId, skillLevel);
        if (grp == null)
        {
            Debug.LogError(
                "[WeaponCharge] spiritshot consume gate: no skillgrp row skillId=" + skillId +
                " level=" + skillLevel + " (Data/Meta/Skillgrp_Interlude.txt)");
            TestLastResult = false;
            return false;
        }

        if (grp.IsMagic == 0)
        {
            TestLastResult = false;
            return false;
        }

        bool consumes = grp.EffectPoint < 0;
        TestLastResult = consumes;
        return consumes;
    }
}