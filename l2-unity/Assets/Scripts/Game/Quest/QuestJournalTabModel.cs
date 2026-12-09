using System;
using System.Collections.Generic;

public enum QuestJournalRowKind
{
    NoQuests,
    Active,
    CompletedHeader,
    Completed
}

public readonly struct QuestJournalRow
{
    public QuestJournalRow(QuestJournalRowKind kind, string text, int questId = 0)
    {
        Kind = kind;
        Text = text;
        QuestId = questId;
    }

    public QuestJournalRowKind Kind { get; }
    public string Text { get; }
    public int QuestId { get; }
}

/// <summary>
/// Rows of the journal tab, built only from <see cref="QuestJournalState"/> (the one mirror of the zone QuestList).
/// No dependency on any window: the tab asks for rows when it is built, when it is opened, and on <see cref="QuestJournalState.Changed"/>.
/// </summary>
public static class QuestJournalTabModel
{
    public const string NoQuestsText = "No quests in progress.";
    public const string CompletedHeaderText = "Completed";

    public static List<QuestJournalRow> Build() => Build(QuestJournalState.Active, QuestJournalState.Completed);

    public static List<QuestJournalRow> Build(IReadOnlyList<QuestInstance> active, IReadOnlyList<int> completed)
    {
        if (active == null)
            throw new ArgumentNullException(nameof(active));
        if (completed == null)
            throw new ArgumentNullException(nameof(completed));

        var rows = new List<QuestJournalRow>(active.Count + completed.Count + 2);
        if (active.Count == 0)
            rows.Add(new QuestJournalRow(QuestJournalRowKind.NoQuests, NoQuestsText));

        for (int i = 0; i < active.Count; i++)
        {
            QuestInstance quest = active[i];
            if (quest == null)
                throw new InvalidOperationException($"{QuestJournalResolver.LogTag} null quest row at index {i} in the active journal.");
            rows.Add(new QuestJournalRow(QuestJournalRowKind.Active, ActiveLine(quest), quest.QuestID));
        }

        if (completed.Count > 0)
        {
            rows.Add(new QuestJournalRow(QuestJournalRowKind.CompletedHeader, CompletedHeaderText));
            for (int i = 0; i < completed.Count; i++)
                rows.Add(new QuestJournalRow(QuestJournalRowKind.Completed, CompletedTitle(completed[i]), completed[i]));
        }

        return rows;
    }

    static string ActiveLine(QuestInstance quest)
    {
        string name = quest.QuestName();
        if (string.IsNullOrEmpty(name))
            name = "Quest " + quest.QuestID;
        string step = quest.QuestProgName();
        return string.IsNullOrEmpty(step) ? name : $"{name} — {step}";
    }

    static string CompletedTitle(int questId)
    {
        string title = QuestJournalResolver.ResolveCompletedTitle(questId)?.Main_name;
        return string.IsNullOrEmpty(title) ? "Quest " + questId : title;
    }
}
