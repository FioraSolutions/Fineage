using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class NetNpcWindows
{
    static void ShowQuests(NetQuestList list)
    {
        // The 5th status tab renders QuestJournalState directly; this feeds the separate QuestWindow only.
        QuestWindow window = QuestPacketServices.Quest;
        if (list.Active == null)
        {
            Debug.LogError("[Net] quest list: Active array is null (zone QuestList packet without journal rows).");
            return;
        }

        if (window == null)
        {
            Debug.LogError(
                $"[Net] quest list: QuestWindow is not bound in QuestPacketServices; {list.Active.Length} quests will not be shown in the quest window.");
            return;
        }

        var quests = new List<QuestInstance>(list.Active.Length);
        for (int i = 0; i < list.Active.Length; i++)
        {
            NetQuestJournal row = list.Active[i];
            quests.Add(QuestInstance.FromNet(new Fineage.Net.Contract.QuestJournalEntryNet
            {
                QuestId = row.QuestId,
                Name = row.Name,
                State = row.State,
                Cond = row.Cond,
                ProgressFlags = row.ProgressFlags,
                JournalWord = row.JournalWord,
                Repeatable = row.Repeatable
            }));
        }

        try
        {
            // Enter-world also pushes QuestList to prefill the journal — never auto-open here.
            // MenuWindow toggles the window before RequestQuestList; AddData fills whatever is visible.
            window.AddData(quests);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Net] quest list: QuestWindow.AddData failed for {quests.Count} quests: {ex}");
        }
    }

    public static void ApplyQuestList(NetQuestList list) => ShowQuests(list);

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
