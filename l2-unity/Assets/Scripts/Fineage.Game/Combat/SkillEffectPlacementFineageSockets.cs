using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Runtime/editor lookup for <c>skill-effect-placement.tsv</c> column
/// <c>fineage_casting_ta_socket</c> (data override; not in retail LineageEffect dump).
/// </summary>
public static class SkillEffectPlacementFineageSockets
{
    public const string WeaponTrail = "weapon_trail";
    public const string CylinderCenter = "cylinder_center";

    struct Key : IEquatable<Key>
    {
        public int SkillId;
        public string Phase;
        public string EffectClass;

        public bool Equals(Key other) =>
            SkillId == other.SkillId &&
            string.Equals(Phase, other.Phase, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(EffectClass, other.EffectClass, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object obj) => obj is Key other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = SkillId;
                h = (h * 397) ^ (Phase != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(Phase) : 0);
                h = (h * 397) ^ (EffectClass != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(EffectClass) : 0);
                return h;
            }
        }
    }

    static Dictionary<Key, string> _byRow;
    static bool _loadAttempted;

    public static bool TryGetCastingTaSocket(
        int skillId,
        string phase,
        string effectClass,
        out string socket)
    {
        socket = null;
        if (skillId <= 0 || string.IsNullOrEmpty(phase) || string.IsNullOrEmpty(effectClass))
            return false;

        EnsureLoaded();
        if (_byRow == null)
            return false;

        var key = new Key
        {
            SkillId = skillId,
            Phase = phase.ToLowerInvariant(),
            EffectClass = effectClass,
        };
        if (!_byRow.TryGetValue(key, out socket) || string.IsNullOrEmpty(socket))
            return false;

        return true;
    }

    static void EnsureLoaded()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;
        _byRow = new Dictionary<Key, string>();

        string path = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", "skills", "skill-effect-placement.tsv"));
        if (!File.Exists(path))
            return;

        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
            return;

        string[] header = lines[0].Split('\t');
        int skillCol = IndexOf(header, "skill_id");
        int phaseCol = IndexOf(header, "phase");
        int effectCol = IndexOf(header, "effect_class");
        int socketCol = IndexOf(header, "fineage_casting_ta_socket");
        if (skillCol < 0 || phaseCol < 0 || effectCol < 0 || socketCol < 0)
            return;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (!int.TryParse(Col(cols, skillCol), NumberStyles.Integer, CultureInfo.InvariantCulture, out int skillId))
                continue;
            string phase = Col(cols, phaseCol).ToLowerInvariant();
            string effect = Col(cols, effectCol);
            string socket = Col(cols, socketCol);
            if (socket.Length == 0)
                continue;
            _byRow[new Key { SkillId = skillId, Phase = phase, EffectClass = effect }] = socket;
        }
    }

    static int IndexOf(string[] header, string name)
    {
        for (int i = 0; i < header.Length; i++)
        {
            if (string.Equals(header[i], name, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    static string Col(string[] cols, int index) =>
        index >= 0 && index < cols.Length ? cols[index].Trim() : string.Empty;

    internal static void EditorResetForTests()
    {
        _byRow = null;
        _loadAttempted = false;
    }
}