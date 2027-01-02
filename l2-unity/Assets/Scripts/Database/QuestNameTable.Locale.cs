using System;
using System.Collections.Generic;
using System.IO;

public partial class QuestNameTable
{
    /// <summary>Reload quest text from locale overlays / retail parallel tables.</summary>
    public void ReloadForLocaleChange() => Initialize();

    void ApplyLocaleTextOverlays()
    {
        string tag = LocalizedTablePathResolver.ActiveLocaleTag();
        string sparse = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(DataFile, tag);
        if (sparse != null)
            MergeQuestTextFromLocaleFile(sparse);

        string parallel = LocalizedTablePathResolver.TryResolveRetailLocaleParallelAbsolute(DataFile, tag);
        if (parallel != null)
            MergeQuestTextFromLocaleFile(parallel);
    }

    void MergeQuestTextFromLocaleFile(string dataPath)
    {
        using var reader = new StreamReader(dataPath);
        string line;
        int index = 0;
        while ((line = reader.ReadLine()) != null)
        {
            if (index == 0)
            {
                index++;
                continue;
            }

            index++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] cells = line.Split('\t');
            if (cells.Length <= indexDescription)
                continue;

            int questId = int.Parse(cells[indexQuestId]);
            int questProg = int.Parse(cells[indexQuestProg]);
            if (!_questNames.TryGetValue(questId, out List<QuestName> steps))
                continue;

            QuestName quest = null;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i].QuestProg == questProg)
                {
                    quest = steps[i];
                    break;
                }
            }

            if (quest == null)
                continue;

            ApplyLocalizedQuestCells(quest, cells);
        }
    }

    void ApplyLocalizedQuestCells(QuestName quest, string[] cells)
    {
        string mainName = DatUtils.CleanupStringOldData(cells[indexMainName]);
        if (!string.IsNullOrEmpty(mainName))
            quest.Main_name = mainName;

        string progName = DatUtils.CleanupStringOldData(cells[indexProgname]);
        if (!string.IsNullOrEmpty(progName))
            quest.ProgName = progName;

        if (cells.Length > indexDescription)
        {
            string description = DatUtils.CleanupStringOldData(cells[indexDescription]);
            if (!string.IsNullOrEmpty(description))
                quest.Description = DatUtils.CleanupStringNewN(description);
        }

        if (cells.Length > indexDescriptionToolTips)
        {
            string toolTips = DatUtils.CleanupStringOldData(cells[indexDescriptionToolTips]);
            if (!string.IsNullOrEmpty(toolTips))
                quest.DescriptionToolTip = toolTips;
        }

        if (cells.Length > indexRequirements)
        {
            string requirements = DatUtils.CleanupStringOldData(cells[indexRequirements]);
            if (!string.IsNullOrEmpty(requirements))
                quest.Requirements = requirements;
        }

        if (cells.Length > indexEntity_name)
        {
            string entityName = DatUtils.CleanupStringOldData(cells[indexEntity_name]);
            if (!string.IsNullOrEmpty(entityName))
                quest.EntityName = entityName;
        }
    }
}