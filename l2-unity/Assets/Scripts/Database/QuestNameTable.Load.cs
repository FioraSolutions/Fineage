using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class QuestNameTable
{
    public QuestName GetQuestName(int questId, int questProg)
    {
        if (_questNames.TryGetValue(questId, out List<QuestName> steps))
        {
            foreach (QuestName quest in steps)
            {
                if (quest.QuestProg == questProg)
                    return quest;
            }
        }

        return null;
    }

    public List<QuestName> GetQuestNames(int questId)
    {
        if (_questNames.TryGetValue(questId, out var list))
            return list;
        return null;
    }

    public List<QuestName> GetQuestsWithLastSubtask()
    {
        List<QuestName> quests = new List<QuestName>();

        foreach (var entry in _questNames)
        {
            QuestName lastQuest = entry.Value[entry.Value.Count - 1];
            quests.Add(lastQuest);
        }

        return quests;
    }

    public const string DataFile = "Data/Meta/Questname-e_interlude.txt";

    /// <summary>Loads the Interlude questname rows. A missing file or a bad row throws with the path; there is no empty-table fallback.</summary>
    public void Initialize()
    {
        string dataPathE = Path.Combine(Application.streamingAssetsPath, DataFile);
        if (!File.Exists(dataPathE))
            throw new FileNotFoundException($"[QuestNameTable] missing {DataFile} (expected at {dataPathE}).", dataPathE);

        _questNames.Clear();
        try
        {
            ReadQuestNameInterlude(dataPathE);
            ApplyLocaleTextOverlays();
        }
        catch (Exception ex)
        {
            _questNames.Clear();
            throw new InvalidDataException($"[QuestNameTable] failed to read {dataPathE}: {ex.Message}", ex);
        }
    }
}
