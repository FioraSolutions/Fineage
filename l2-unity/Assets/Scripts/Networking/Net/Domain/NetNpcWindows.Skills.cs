using System;
using UnityEngine;

/// <summary>
/// Skill learn / skill enchant / item enchant NPC packets onto the existing windows.
/// Split out of the former NetNpcWindows.Quest.cs: those handlers never belonged to the quest window.
/// </summary>
public static partial class NetNpcWindows
{
    public static void ApplyAcquireSkillList(AcquireSkillListDto list)
    {
        SkillLearnWindow window = SkillLearnPacketServices.SkillLearn;
        if (window == null || list == null || list.AcquireList == null)
            return;
        Close();
        try
        {
            window.ShowWindow();
            window.AddData(list.AcquireList);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Net] acquire skill list: " + ex.Message);
        }
    }

    public static void ApplyAcquireSkillInfo(AcquireSkillInfoDto info)
    {
        DescriptionSkillWindow window = SkillLearnPacketServices.SkillDesc;
        if (window == null || info == null)
            return;
        try
        {
            window.ShowWindow();
            window.AddData(info);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Net] acquire skill info: " + ex.Message);
        }
    }

    public static void ApplyEnchantResult(NetEnchantResult result)
    {
        EnchantWindow window = ItemEnchantPacketServices.Enchant;
        try
        {
            window?.ApplyZoneResult(result);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Net] enchant result: " + ex.Message);
        }
    }

    public static void ApplyEnchantSkillList(Fineage.Net.Contract.EnchantSkillListEntryNet[] rows)
    {
        if (rows == null || rows.Length == 0)
            return;
        Debug.Log($"[Net] EnchantSkillList ({rows.Length} rows); UI seam pending");
    }

    public static void ApplyEnchantSkillInfo(Fineage.Net.Contract.EnchantSkillInfoNetMsg info)
    {
        Debug.Log(
            $"[Net] EnchantSkillInfo skill={info.SkillId} level={info.Level} "
            + $"sp={info.SpCost} exp={info.ExpCost} rate={info.Rate}; UI seam pending");
    }
}
