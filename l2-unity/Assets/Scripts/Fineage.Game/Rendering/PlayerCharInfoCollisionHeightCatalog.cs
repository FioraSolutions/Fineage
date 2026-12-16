using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// CharInfo / UserInfo <c>CollisionHeight</c> (appearance double) per base class, from
/// <c>docs/interlude-ref/dats/player-charinfo-collision-height.tsv</c>.
/// </summary>
public static class PlayerCharInfoCollisionHeightCatalog
{
    const string TsvName = "player-charinfo-collision-height.tsv";

    static Dictionary<int, float> _byClassId;

    public static float CollisionHeightUu(int classId)
    {
        EnsureLoaded();
        if (_byClassId.TryGetValue(classId, out float uu))
            return uu;

        throw new InvalidOperationException(
            "[QuestArrow] No CharInfo CollisionHeight row for class_id=" + classId.ToString(CultureInfo.InvariantCulture)
            + " in docs/interlude-ref/dats/" + TsvName + ".");
    }

    static void EnsureLoaded()
    {
        if (_byClassId != null)
            return;

        string path = Path.Combine(DocsInterludeRefRoot(), "dats", TsvName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "[QuestArrow] Missing CharInfo collision catalog at '" + path + "'.", path);
        }

        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
        {
            throw new InvalidOperationException(
                "[QuestArrow] CharInfo collision catalog '" + path + "' has no data rows.");
        }

        string[] header = lines[0].Split('\t');
        int classCol = IndexOf(header, "class_id");
        int heightCol = IndexOf(header, "collision_height_uu");
        var map = new Dictionary<int, float>();
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            string[] cols = line.Split('\t');
            if (cols.Length <= Math.Max(classCol, heightCol))
                continue;

            int id = int.Parse(cols[classCol].Trim(), CultureInfo.InvariantCulture);
            float uu = float.Parse(cols[heightCol].Trim(), CultureInfo.InvariantCulture);
            if (uu <= 0f)
            {
                throw new InvalidOperationException(
                    "[QuestArrow] CharInfo collision height must be positive (class_id=" + id + ").");
            }

            map[id] = uu;
        }

        _byClassId = map;
    }

    static string DocsInterludeRefRoot()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref"));
    }

    static int IndexOf(string[] header, string name)
    {
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i] == name)
                return i;
        }

        throw new InvalidOperationException("[QuestArrow] CharInfo collision catalog missing column '" + name + "'.");
    }

#if UNITY_INCLUDE_TESTS
    internal static void ResetForTests() => _byClassId = null;
#endif
}