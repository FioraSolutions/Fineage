using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>Player quest journal mirror + tracked quest for the shared HUD direction marker.</summary>
public static class QuestJournalState
{
    static readonly List<QuestInstance> _active = new();
    static readonly List<int> _completed = new();
    static QuestDirectionTarget _direction = QuestDirectionTarget.Hidden;
    static byte[] _completedMask = new byte[QuestMarkResolver.CompletedMaskBytes];

    public static IReadOnlyList<QuestInstance> Active => _active;
    public static IReadOnlyList<int> Completed => _completed;
    public static QuestDirectionTarget Direction => _direction;

    public static int TrackedQuestId { get; set; }

    /// <summary>Retail OneTimeQuest bitmap (128 bytes, Engine.dll 0x1060faf0 fold) rebuilt from every QuestList.</summary>
    public static bool IsCleared(int questId) => QuestMarkResolver.IsBitSet(_completedMask, questId);

    public static bool IsActive(int questId)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            if (_active[i].QuestID == questId)
                return true;
        }
        return false;
    }

    /// <summary>Raised after every QuestList from the zone, once <see cref="Active"/>/<see cref="Completed"/> are replaced.</summary>
    public static event Action Changed;

    /// <summary>Drops the mirror (logout / tests). Raises <see cref="Changed"/> so the journal views empty out too.</summary>
    public static void Reset()
    {
        _active.Clear();
        _completed.Clear();
        _completedMask = new byte[QuestMarkResolver.CompletedMaskBytes];
        _direction = QuestDirectionTarget.Hidden;
        TrackedQuestId = 0;
        RaiseChanged();
    }

    static void RaiseChanged()
    {
        Action handlers = Changed;
        if (handlers == null)
            return;
        foreach (Delegate d in handlers.GetInvocationList())
        {
            try
            {
                ((Action)d)();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }

    public static void ApplyQuestList(QuestListNetMsg list)
    {
        // The zone sends the retail OneTimeQuest bitmap itself (backend QuestMachine.SetCompletedBit, same fold).
        byte[] mask = list?.CompletedMask;
        if (mask == null || mask.Length != QuestMarkResolver.CompletedMaskBytes)
            throw new System.IO.InvalidDataException($"[QuestJournal] QuestList CompletedMask has {mask?.Length ?? 0} bytes, expected {QuestMarkResolver.CompletedMaskBytes} (retail OneTimeQuest bitmap).");
        _active.Clear();
        _completed.Clear();

        if (list?.Active != null)
        {
            for (int i = 0; i < list.Active.Length; i++)
            {
                QuestJournalEntryNet row = list.Active[i];
                if (row == null || row.QuestId <= 0)
                    continue;
                _active.Add(QuestInstance.FromNet(row));
            }
        }

        _completedMask = mask;

        int[] done = list?.CompletedQuestIds;
        if (done != null)
        {
            for (int i = 0; i < done.Length; i++)
            {
                if (done[i] > 0)
                    _completed.Add(done[i]);
            }
        }


        if (TrackedQuestId <= 0 && _active.Count > 0)
            TrackedQuestId = _active[0].QuestID;

        QuestJournalRewardCatalog.Apply(list);
        RaiseChanged();
    }

    public static void ApplyDirection(QuestDirectionNetMsg msg)
    {
        if (msg == null || !msg.Show)
        {
            _direction = QuestDirectionTarget.Hidden;
            return;
        }

        _direction = new QuestDirectionTarget(msg.QuestId, msg.X, msg.Y, msg.Z);
    }

    /// <summary>Raised when the server names the current quest (ExShowQuestMark → retail QuestTreeWnd event 730).</summary>
    public static event Action<int> CurrentQuestSelected;

    public static void SelectCurrent(int questId)
    {
        TrackedQuestId = questId;
        CurrentQuestSelected?.Invoke(questId);
    }

    public static QuestInstance TrackedQuest()
    {
        if (TrackedQuestId > 0)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].QuestID == TrackedQuestId)
                    return _active[i];
            }
        }

        return _active.Count > 0 ? _active[0] : null;
    }

    public static void RefreshDirectionFromMetadata()
    {
        QuestInstance quest = TrackedQuest();
        if (quest == null)
        {
            _direction = QuestDirectionTarget.Hidden;
            return;
        }

        QuestName row = QuestJournalResolver.ResolveStep(quest);
        if (row == null || !row.HasWorldTarget)
        {
            _direction = QuestDirectionTarget.Hidden;
            return;
        }

        _direction = new QuestDirectionTarget(quest.QuestID, row.QuestWorldX, row.QuestWorldY, row.QuestWorldZ);
    }
}

public readonly struct QuestDirectionTarget
{
    public static readonly QuestDirectionTarget Hidden = new(0, 0, 0, 0, false);

    public QuestDirectionTarget(int questId, int x, int y, int z, bool show = true)
    {
        QuestId = questId;
        X = x;
        Y = y;
        Z = z;
        Show = show;
    }

    public int QuestId { get; }
    public int X { get; }
    public int Y { get; }
    public int Z { get; }
    public bool Show { get; }
}