using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Mobius CT0 Interlude class-template collision cylinders (CharInfo / UserInfo appearance doubles).
/// Source: <c>StreamingAssets/Data/Meta/player-class-collision.tsv</c> transcribed from
/// <c>Fineage-Backend/data/classes.json</c>.
/// </summary>
public static class PlayerClassCollisionTable
{
    public const string RelativePath = "Data/Meta/player-class-collision.tsv";

    struct Row
    {
        public float MaleHeightUu;
        public float MaleRadiusUu;
        public float FemaleHeightUu;
        public float FemaleRadiusUu;
    }

    static Dictionary<int, Row> _byClassId;

    public static bool TryGet(int classId, int sex, out float heightUu, out float radiusUu)
    {
        EnsureLoaded();
        heightUu = 0f;
        radiusUu = 0f;
        if (!_byClassId.TryGetValue(classId, out Row row))
            return false;

        bool female = sex == 1;
        heightUu = female ? row.FemaleHeightUu : row.MaleHeightUu;
        radiusUu = female ? row.FemaleRadiusUu : row.MaleRadiusUu;
        return heightUu > 0.0001f && radiusUu > 0.0001f;
    }

    public static void Require(int classId, int sex, out float heightUu, out float radiusUu)
    {
        if (TryGet(classId, sex, out heightUu, out radiusUu))
            return;

        throw new InvalidOperationException(
            "[PlayerPawnCollision] No class-template collision cylinder for class_id="
            + classId.ToString(CultureInfo.InvariantCulture)
            + " sex="
            + sex.ToString(CultureInfo.InvariantCulture)
            + " in StreamingAssets/"
            + RelativePath
            + ".");
    }

    static void EnsureLoaded()
    {
        if (_byClassId != null)
            return;

        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "[PlayerPawnCollision] Missing class collision table at '" + path + "'.", path);
        }

        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
        {
            throw new InvalidOperationException(
                "[PlayerPawnCollision] Class collision table '" + path + "' has no data rows.");
        }

        string[] header = lines[0].Split('\t');
        int classCol = IndexOf(header, "class_id");
        int mhCol = IndexOf(header, "collision_height_male_uu");
        int mrCol = IndexOf(header, "collision_radius_male_uu");
        int fhCol = IndexOf(header, "collision_height_female_uu");
        int frCol = IndexOf(header, "collision_radius_female_uu");
        var map = new Dictionary<int, Row>();
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            string[] cols = line.Split('\t');
            int maxCol = Math.Max(classCol, Math.Max(mhCol, Math.Max(mrCol, Math.Max(fhCol, frCol))));
            if (cols.Length <= maxCol)
                continue;

            int id = int.Parse(cols[classCol].Trim(), CultureInfo.InvariantCulture);
            var row = new Row
            {
                MaleHeightUu = ParsePositive(cols[mhCol], id, "collision_height_male_uu"),
                MaleRadiusUu = ParsePositive(cols[mrCol], id, "collision_radius_male_uu"),
                FemaleHeightUu = ParsePositive(cols[fhCol], id, "collision_height_female_uu"),
                FemaleRadiusUu = ParsePositive(cols[frCol], id, "collision_radius_female_uu")
            };
            map[id] = row;
        }

        _byClassId = map;
    }

    static float ParsePositive(string text, int classId, string column)
    {
        float v = float.Parse(text.Trim(), CultureInfo.InvariantCulture);
        if (v <= 0f)
        {
            throw new InvalidOperationException(
                "[PlayerPawnCollision] "
                + column
                + " must be positive (class_id="
                + classId.ToString(CultureInfo.InvariantCulture)
                + ").");
        }

        return v;
    }

    static int IndexOf(string[] header, string name)
    {
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i] == name)
                return i;
        }

        throw new InvalidOperationException(
            "[PlayerPawnCollision] Class collision table missing column '" + name + "'.");
    }
}