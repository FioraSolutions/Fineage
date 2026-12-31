using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public partial class SkillNameTable
{
    public static void Bind(SkillNameTable table)
    {
        if (table != null)
            _instance = table;
    }

    public static void Unbind() => _instance = null;

    public SkillNameData GetName(int id, int level)
    {
        if (_names != null
            && _names.TryGetValue(id, out Dictionary<int, SkillNameData> byLevel)
            && byLevel != null
            && byLevel.TryGetValue(level, out SkillNameData row)
            && row != null)
            return row;

        return ResolveMissing(id, level);
    }

    SkillNameData ResolveMissing(int id, int level)
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSkillNameRelativePath);
        long key = PackKey(id, level);
        if (_loggedMissingKeys.Add(key))
        {
            Debug.LogError(
                "SkillNameTable: missing skillname id="
                + id
                + " level="
                + level
                + " in table path=\""
                + dataPath
                + "\"");
        }

        return new SkillNameData
        {
            Id = id,
            Level = level,
            Name = "[text " + id + "]",
        };
    }

    static long PackKey(int id, int level) => ((long)id << 32) | (uint)level;
}
