using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Launch-phase index of authoritative Interlude <c>skill-effect-placement</c> rows (#3569 phase 2).
/// Keys: skill_visual_id + generator launch phase + <c>LineageEffect.*</c> class.
/// Used by <c>L2EffectSkillLaunchTable</c> so attach/bone/on_target match retail skill.usk without per-skill hacks.
/// </summary>
public static class SkillEffectPlacementLaunchLookup
{
    public const string IndexFileName = "skill-effect-placement-launch-index.txt";

    public sealed class Entry
    {
        public int AttachOn;
        public string Bone = string.Empty;
        public bool HasOnTarget;
        public bool OnTarget;
        public bool RelativeToCylinder = true;
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;
        public bool HasSpawnDelay;
        public float SpawnDelay;
    }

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
                h = (h * 397) ^
                    (EffectClass != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(EffectClass) : 0);
                return h;
            }
        }
    }

    static Dictionary<Key, Entry> _byRow;
    static bool _loadAttempted;

    public static bool TryGet(int skillId, string launchPhase, string effectClass, out Entry entry)
    {
        entry = null;
        if (skillId <= 0 || string.IsNullOrEmpty(launchPhase) || string.IsNullOrEmpty(effectClass))
            return false;

        EnsureLoaded();
        if (_byRow == null)
            return false;

        string normalizedClass = NormalizeEffectClass(effectClass);
        var key = new Key
        {
            SkillId = skillId,
            Phase = launchPhase.Trim(),
            EffectClass = normalizedClass,
        };
        if (!_byRow.TryGetValue(key, out Entry found))
            return false;

        entry = found;
        return true;
    }

    /// <summary>Fills launch-table fields from the retail placement index when a row exists.</summary>
    public static void ApplyInterludeOverlay(
        int skillId,
        string launchPhase,
        string effectClass,
        ref int attachOn,
        ref bool hasAttachOn,
        ref string bone,
        ref bool onTarget,
        ref bool hasOnTarget)
    {
        if (!TryGet(skillId, launchPhase, effectClass, out Entry entry))
            return;

        hasAttachOn = true;
        attachOn = entry.AttachOn;
        if (!string.IsNullOrEmpty(entry.Bone))
            bone = entry.Bone;
        if (entry.HasOnTarget)
        {
            hasOnTarget = true;
            onTarget = entry.OnTarget;
        }
    }

    public static string NormalizeEffectClass(string effectClass)
    {
        if (string.IsNullOrEmpty(effectClass))
            return string.Empty;
        string trimmed = effectClass.Trim();
        if (trimmed.StartsWith("LineageEffect.", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        return "LineageEffect." + trimmed;
    }

    static void EnsureLoaded()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;
        _byRow = new Dictionary<Key, Entry>();

        string path = ResolveIndexPath();
        if (path == null || !File.Exists(path))
        {
            Debug.LogError(
                "[SkillVisual] missing skill-effect-placement-launch-index at " +
                (path ?? "(null)") + "; launch attach overlay unavailable (Refs #3569)");
            return;
        }

        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
            return;

        string[] header = lines[0].Split('\t');
        int skillCol = IndexOf(header, "skill_id");
        int phaseCol = IndexOf(header, "phase");
        int effectCol = IndexOf(header, "effect_class");
        int attachCol = IndexOf(header, "attach_on");
        int boneCol = IndexOf(header, "attach_bone_name");
        int onTargetCol = IndexOf(header, "b_spawn_on_target");
        int relCol = IndexOf(header, "b_relative_to_cylinder");
        int oxCol = IndexOf(header, "offset_x");
        int oyCol = IndexOf(header, "offset_y");
        int ozCol = IndexOf(header, "offset_z");
        int delayCol = IndexOf(header, "spawn_delay");
        if (skillCol < 0 || phaseCol < 0 || effectCol < 0 || attachCol < 0)
        {
            Debug.LogError(
                "[SkillVisual] skill-effect-placement-launch-index header missing required columns");
            return;
        }

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (!int.TryParse(Col(cols, skillCol), NumberStyles.Integer, CultureInfo.InvariantCulture, out int skillId))
                continue;

            string phase = Col(cols, phaseCol);
            string effect = NormalizeEffectClass(Col(cols, effectCol));
            if (phase.Length == 0 || effect.Length == 0)
                continue;

            if (!int.TryParse(Col(cols, attachCol), NumberStyles.Integer, CultureInfo.InvariantCulture, out int attachOn))
                attachOn = 0;

            var entry = new Entry
            {
                AttachOn = attachOn,
                Bone = boneCol >= 0 ? Col(cols, boneCol) : string.Empty,
                RelativeToCylinder = relCol < 0 || ParseBool(Col(cols, relCol), defaultValue: true),
                OffsetX = ParseFloat(cols, oxCol),
                OffsetY = ParseFloat(cols, oyCol),
                OffsetZ = ParseFloat(cols, ozCol),
            };

            string onTargetText = onTargetCol >= 0 ? Col(cols, onTargetCol) : string.Empty;
            if (onTargetText.Length > 0)
            {
                entry.HasOnTarget = true;
                entry.OnTarget = ParseBool(onTargetText);
            }

            string delayText = delayCol >= 0 ? Col(cols, delayCol) : string.Empty;
            if (delayText.Length > 0 && float.TryParse(
                    delayText,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float delay))
            {
                entry.HasSpawnDelay = true;
                entry.SpawnDelay = delay;
            }

            _byRow[new Key { SkillId = skillId, Phase = phase, EffectClass = effect }] = entry;
        }
    }

    static string ResolveIndexPath()
    {
        string streaming = Path.Combine(
            Application.streamingAssetsPath,
            "Data",
            "Meta",
            "SkillVisual",
            IndexFileName);
        if (File.Exists(streaming))
            return Path.GetFullPath(streaming);

        string docs = Path.GetFullPath(
            Path.Combine(
                Application.dataPath,
                "..",
                "docs",
                "interlude-ref",
                "skills",
                "skill-effect-placement-launch-index.tsv"));
        return File.Exists(docs) ? docs : streaming;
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

    static bool ParseBool(string text, bool defaultValue = false) =>
        string.Equals(text, "1", StringComparison.Ordinal) ||
        string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) ||
        (text.Length == 0 && defaultValue);

    static float ParseFloat(string[] cols, int index)
    {
        if (index < 0 || index >= cols.Length)
            return 0f;
        return float.TryParse(
            cols[index].Trim(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out float v)
            ? v
            : 0f;
    }

    internal static void EditorResetForTests()
    {
        _byRow = null;
        _loadAttempted = false;
    }
}