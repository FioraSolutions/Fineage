using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class NpcgrpTable
{
    public Npcgrp GetNpcgrp(int id) {
        if (_npcgrps == null)
            return null;
        if (_npcgrps.TryGetValue(id, out Npcgrp npcgrp) && npcgrp != null)
            return npcgrp;

        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcgrpRelativePath);
        if (_loggedMissingNpcIds.Add(id))
        {
            Debug.LogError(
                "NpcgrpTable: missing npcgrp npc_id="
                + id
                + " in table path=\""
                + dataPath
                + "\"");
        }

        return null;
    }

    static void ParsePropertyList(Npcgrp npcgrp, string value)
    {
        if (npcgrp == null || string.IsNullOrEmpty(value))
            return;
        string[] parts = DatUtils.ParseArray(value);
        if (parts == null || parts.Length < 2)
            return;

        int pairCount = parts.Length / 2;
        int[] ids = new int[pairCount];
        int[] levels = new int[pairCount];
        int written = 0;
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            if (!int.TryParse(parts[i], out int skillId) || skillId <= 0)
                continue;
            if (!int.TryParse(parts[i + 1], out int level) || level <= 0)
                level = 1;
            ids[written] = skillId;
            levels[written] = level;
            written++;
        }

        if (written == 0)
            return;
        if (written != pairCount)
        {
            System.Array.Resize(ref ids, written);
            System.Array.Resize(ref levels, written);
        }

        npcgrp.PropertySkillIds = ids;
        npcgrp.PropertySkillLevels = levels;
    }

    /// <summary>
    /// TargetStatusWnd NpcInfo icons come from the Interlude client npcgrp (<c>UIDATA_NPC.GetNpcProperty</c>,
    /// TargetStatusWnd.uc:282-289). Npcgrp.txt is a Classic export: for many NPCs it appends later-chronicle
    /// passives and changes levels (Festering Bat 20433: race 4416 level 4 instead of Interlude 3), which painted
    /// icons retail never shows. The property list of every NPC the Interlude npcgrp knows is replaced by the
    /// Interlude one.
    /// </summary>
    void ApplyInterludePropertyLists()
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/NpcgrpPropertyList_Interlude.txt");
        if (!File.Exists(dataPath))
        {
            throw new InterludeDataMissingException(
                "npcgrp property_list",
                "NpcgrpPropertyList_Interlude.txt",
                "Data/Meta/NpcgrpPropertyList_Interlude.txt",
                "Interlude npcgrp property lists for the target window are missing.");
        }

        foreach (string raw in File.ReadAllLines(dataPath))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            string[] cols = line.Split('	');
            if (cols.Length < 1 || !int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int npcId))
                continue;
            if (!_npcgrps.TryGetValue(npcId, out Npcgrp npcgrp) || npcgrp == null)
                continue;

            string[] parts = cols.Length > 1 && cols[1].Length > 0
                ? cols[1].Split(';')
                : System.Array.Empty<string>();

            var ids = new List<int>();
            var levels = new List<int>();
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int skillId) || skillId <= 0)
                    continue;
                if (!int.TryParse(parts[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) || level <= 0)
                    level = 1;
                ids.Add(skillId);
                levels.Add(level);
            }

            npcgrp.PropertySkillIds = ids.Count > 0 ? ids.ToArray() : null;
            npcgrp.PropertySkillLevels = levels.Count > 0 ? levels.ToArray() : null;
        }
    }
}
