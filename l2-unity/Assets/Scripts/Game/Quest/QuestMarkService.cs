using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Overhead quest mark per NPC template: npcgrp quest list (generated Data/Meta/NpcQuestList_interlude.txt)
/// → <see cref="QuestMarkResolver"/> (port of Engine.dll IsShowQuestMark 0x1062ae30).
/// Results are cached per npc id and dropped when the inputs change: QuestList (journal + OneTimeQuest bits),
/// inventory, and the local player's level / class (UserInfo / StatusUpdate). A new NPC (NpcInfo) resolves on first draw.
/// </summary>
public static class QuestMarkService
{
    public const string DataFile = "Data/Meta/NpcQuestList_interlude.txt";
    const string LogTag = "[QuestMark]";

    static Dictionary<int, int[]> _npcQuests;
    static bool _loadFailed;
    static readonly Dictionary<int, QuestMarkKind> _cache = new();
    static int _cacheLevel = -1;
    static int _cacheClass = -1;
    static bool _journalHooked;
    static PlayerInventory _hookedInventory;

    sealed class LocalPlayer : IQuestMarkPlayer
    {
        public int Level { get; set; }
        public int ClassId { get; set; }
        public bool IsActive(int questId) => QuestJournalState.IsActive(questId);
        public bool IsCleared(int questId) => QuestJournalState.IsCleared(questId);
        public bool HasItem(int itemId) => PlayerInventory.Instance != null && PlayerInventory.Instance.HasItemId(itemId);
    }

    static readonly LocalPlayer _player = new();

    /// <summary>Mark for an NPC template id, or <see cref="QuestMarkKind.None"/> when it offers no quest or none passes.</summary>
    public static QuestMarkKind Resolve(int npcId)
    {
        if (npcId <= 0)
            return QuestMarkKind.None;

        if (_loadFailed)
            return QuestMarkKind.None; // the load exception (file + line) was already thrown once.
        EnsureLoaded();
        if (!_npcQuests.TryGetValue(npcId, out int[] quests))
            return QuestMarkKind.None;

        PlayerEntity pe = PlayerEntity.Instance;
        if (pe == null || pe.Stats == null || pe.Identity == null)
            return QuestMarkKind.None; // no local player yet (world not entered); nothing to evaluate against.

        HookInvalidation();
        int level = pe.Stats.Level;
        int classId = pe.Identity.PlayerClass;
        if (level != _cacheLevel || classId != _cacheClass)
        {
            _cache.Clear();
            _cacheLevel = level;
            _cacheClass = classId;
        }

        if (_cache.TryGetValue(npcId, out QuestMarkKind kind))
            return kind;

        _player.Level = level;
        _player.ClassId = classId;
        QuestNameTable table = TablePacketServices.QuestNames;
        if (table == null)
            throw new InvalidOperationException($"{LogTag} QuestNameTable is not initialized (npc {npcId}).");
        kind = QuestMarkResolver.Resolve(quests, id => table.GetQuestName(id, 1), _player);
        _cache[npcId] = kind;
        return kind;
    }

    public static void Invalidate() => _cache.Clear();

    static void HookInvalidation()
    {
        if (!_journalHooked)
        {
            QuestJournalState.Changed += Invalidate;
            _journalHooked = true;
        }

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null && inv != _hookedInventory)
        {
            if (_hookedInventory != null)
                _hookedInventory.InventoryChanged -= Invalidate;
            inv.InventoryChanged += Invalidate;
            _hookedInventory = inv;
            _cache.Clear();
        }
    }

    static void EnsureLoaded()
    {
        if (_npcQuests != null)
            return;

        _loadFailed = true;
        string path = Path.Combine(Application.streamingAssetsPath, DataFile);
        if (!File.Exists(path))
            throw new FileNotFoundException($"{LogTag} missing {DataFile} (expected at {path}); run scripts/gen-npc-quest-list.py.", path);

        var map = new Dictionary<int, int[]>();
        string[] lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length != 2)
                throw new InvalidDataException($"{LogTag} {DataFile} line {i + 1}: expected npc_id<TAB>quest_ids, got '{line}'.");
            string[] ids = cols[1].Split(',');
            var quests = new int[ids.Length];
            for (int k = 0; k < ids.Length; k++)
                quests[k] = int.Parse(ids[k]);
            map.Add(int.Parse(cols[0]), quests);
        }

        _npcQuests = map;
        _loadFailed = false;
    }
}
