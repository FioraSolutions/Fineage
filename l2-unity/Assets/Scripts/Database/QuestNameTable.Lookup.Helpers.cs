using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class QuestNameTable
{
    private QuestName CreateModel(string[] ids , int quest_id)
    {
        QuestName quest = new QuestName();

        int questProg = int.Parse(ids[indexQuestProg]);
        string mainName = DatUtils.CleanupStringOldData(ids[indexMainName]);
        string progName = DatUtils.CleanupStringOldData(ids[indexProgname]);
        string description = DatUtils.CleanupStringOldData(ids[indexDescription]);
        string descriptionToolTips = DatUtils.CleanupStringOldData(ids[indexDescriptionToolTips]);
        int questType = int.Parse(ids[indexQuestType]);
        int lvlMin = int.Parse(ids[indexLvlMin]);
        int lvlMax = int.Parse(ids[indexLvlMax]);
        string requirements = DatUtils.CleanupStringOldData(ids[indexRequirements]);
        string entity_name = DatUtils.CleanupStringOldData(ids[indexEntity_name]);
        int repeat = int.Parse(ids[indexRepaet]);
        int areaId = int.Parse(ids[indexAreaId]);
        if (ids.Length > indexQuestWorldX && float.TryParse(ids[indexQuestWorldX], out float qx))
            quest.QuestWorldX = (int)qx;
        if (ids.Length > indexQuestWorldY && float.TryParse(ids[indexQuestWorldY], out float qy))
            quest.QuestWorldY = (int)qy;
        if (ids.Length > indexQuestWorldZ && float.TryParse(ids[indexQuestWorldZ], out float qz))
            quest.QuestWorldZ = (int)qz;
        if (ids.Length > indexContactNpcId && int.TryParse(ids[indexContactNpcId], out int contactNpc))
            quest.ContactNpcId = contactNpc;
        if (ids.Length > indexContactNpcX && float.TryParse(ids[indexContactNpcX], out float cx))
            quest.ContactNpcX = (int)cx;
        if (ids.Length > indexContactNpcY && float.TryParse(ids[indexContactNpcY], out float cy))
            quest.ContactNpcY = (int)cy;
        if (ids.Length > indexContactNpcZ && float.TryParse(ids[indexContactNpcZ], out float cz))
            quest.ContactNpcZ = (int)cz;
        quest.Quest_id = quest_id;
        quest.QuestProg = questProg;
        // UIDATA_QUEST.GetQuestItem: cnt1 items[] + cnt2 num_items[] (same count), every listed item is a journal row.
        int[] itemIds = ParseCountedIds(ids, indexItemCount, indexItem0, itemSlots, quest_id, "items");
        int[] itemNums = ParseCountedIds(ids, indexNumItemCount, indexNumItem0, itemSlots, quest_id, "num_items");
        if (itemIds.Length != itemNums.Length)
            throw new InvalidDataException($"[QuestNameTable] quest {quest_id} step {questProg}: cnt1 {itemIds.Length} != cnt2 {itemNums.Length}.");
        for (int slot = 0; slot < itemIds.Length; slot++)
            quest.AddRequiredItem(itemIds[slot], itemNums[slot]);
        if (!int.TryParse(ids[indexGetItemInQuest], out int minimapOnly) || minimapOnly < 0 || minimapOnly > 1)
            throw new InvalidDataException($"[QuestNameTable] quest {quest_id} step {questProg}: get_item_in_quest '{ids[indexGetItemInQuest]}' is not 0/1.");
        quest.MinimapOnly = minimapOnly == 1;

        quest.SetClassLimit(ParseCountedIds(ids, indexClassLimitCount, indexClassLimit0, classLimitSlots, quest_id, "req_class"));
        quest.SetHaveItems(ParseCountedIds(ids, indexHaveItemCount, indexHaveItem0, haveItemSlots, quest_id, "req_item"));
        quest.ClearedQuest = int.Parse(ids[indexClearedQuest]);
        quest.OrAnd = int.Parse(ids[indexOrAnd]);

        quest.Main_name = mainName;
        quest.ProgName = progName;
        quest.Description = DatUtils.CleanupStringNewN(description);
        quest.DescriptionToolTip = descriptionToolTips;
        quest.QuestType = questType;
        quest.LvlMin = lvlMin;
        quest.LvlMax = lvlMax;
        quest.Requirements = requirements;
        quest.EntityName = entity_name;
        quest.Repeat = repeat;
        quest.AreaId = areaId;
        if (ids.Length > indexClanPetQuest && int.TryParse(ids[indexClanPetQuest], out int clanPet))
            quest.ClanPetQuest = clanPet;

        return quest;
    }

    /// <summary>cnt column followed by fixed slots; the first cnt slots must be ints, the rest empty.</summary>
    private static int[] ParseCountedIds(string[] ids, int countCol, int firstCol, int slots, int questId, string name)
    {
        int count = int.Parse(ids[countCol]);
        if (count < 0 || count > slots)
            throw new InvalidDataException($"[QuestNameTable] quest {questId}: {name} count {count} outside 0..{slots}.");
        var result = new int[count];
        for (int i = 0; i < count; i++)
            result[i] = int.Parse(ids[firstCol + i]);
        return result;
    }

    private void DebugPrint()
    {
        foreach (KeyValuePair<int, List<QuestName>> entry in _questNames)
        {
            foreach(QuestName name in entry.Value)
            {
                //EntityName берем последнего из списка он и будет Клиентом в форме или источником
                // Debug.Log(" ID Номер quest " + entry.Key + " value " + name.Main_name + " entityName " + name.EntityName + " questType " + name.Repeat);
            }
            
        }
    }
}
