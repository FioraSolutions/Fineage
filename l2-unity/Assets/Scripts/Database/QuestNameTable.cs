using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VContainer;

public partial class QuestNameTable
{
    private static QuestNameTable _instance;
    // Instance state: the DI-registered table and the obsolete static Instance each own their rows.
    // It used to be static and created only by the Instance getter, so the injected table never had a dictionary.
    private readonly Dictionary<int, List<QuestName>> _questNames = new Dictionary<int, List<QuestName>>();

    private const int indexQuestId = 1;
    private const int indexQuestProg = 2;
    private const int indexMainName = 3;
    private const int indexProgname = 4;
    private const int indexDescription = 5;
    private const int indexDescriptionToolTips = 51; // short_description (53 is req_class[0])
    private const int indexQuestType = 41;
    private const int indexClanPetQuest = 128;

    private const int indexLvlMin = 39;
    private const int indexLvlMax = 40;
    private const int indexRequirements = 50;

    private const int indexEntity_name = 42;
    //maybe not true
    private const int indexRepaet= 41;
    private const int indexAreaId = 131;
    private const int indexQuestWorldX = 36;
    private const int indexQuestWorldY = 37;
    private const int indexQuestWorldZ = 38;
    private const int indexContactNpcId = 46;
    private const int indexContactNpcX = 47;
    private const int indexContactNpcY = 48;
    private const int indexContactNpcZ = 49;
    // IsShowQuestMark columns (0-based in the tab row; header numbering + 1 for the leading tag).
    private const int indexClassLimitCount = 52;   // cnt3
    private const int indexClassLimit0 = 53;       // req_class[0..68]
    private const int classLimitSlots = 69;
    private const int indexHaveItemCount = 122;    // cnt4
    private const int indexHaveItem0 = 123;        // req_item[0..4]
    private const int haveItemSlots = 5;
    private const int indexClearedQuest = 129;     // req_quest_complete
    private const int indexOrAnd = 130;            // UNK_3 (or_and)
    private const int indexItemCount = 6;          // cnt1
    private const int indexItem0 = 7;              // items[0..13]
    private const int indexNumItemCount = 21;      // cnt2
    private const int indexNumItem0 = 22;          // num_items[0..13]
    private const int itemSlots = 14;
    private const int indexGetItemInQuest = 43;    // get_item_in_quest = UIDATA_QUEST.IsMinimapOnly
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static QuestNameTable Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new QuestNameTable();
            }

            return _instance;
        }
    }



  






}
