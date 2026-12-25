using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Official MeshAnimation notify bindings (time + object + authored waves).
/// Loaded from the lossless ukx dump table; no invented timings.
/// </summary>
public static class AnimNotifyTable
{
    public const string RelativePath = "Data/Meta/AnimNotifies/anim-sequence-notifies.tsv";
    public const string SequencesRelativePath = "Data/Meta/AnimNotifies/anim-sequences.tsv";

    public readonly struct SequenceClock
    {
        public readonly string Animation;
        public readonly string Sequence;
        public readonly int FrameCount;
        public readonly float Rate;

        public SequenceClock(string animation, string sequence, int frameCount, float rate)
        {
            Animation = animation;
            Sequence = sequence;
            FrameCount = frameCount;
            Rate = rate;
        }
    }

    public static Func<string> TextOverride;
    public static Func<string> SequencesTextOverride;
    public static Action<string> ErrorLogged;

    static readonly Dictionary<string, List<AnimNotifyBinding>> BySequence =
        new Dictionary<string, List<AnimNotifyBinding>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, List<AnimNotifyBinding>> ByMeshSequence =
        new Dictionary<string, List<AnimNotifyBinding>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, List<string>> AnimationsBySequence =
        new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, HashSet<string>> SequencesByAnimation =
        new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> SequenceNames =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, SequenceClock> SequenceClocks =
        new Dictionary<string, SequenceClock>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> SequenceClockAnimations =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static bool _sequencesLoaded;
    // Footstep variant cursor and "missing surface logged" set belong to the loaded table: every
    // LoadFrom (the one production load path) starts them empty, so nothing process-wide leaks
    // across table loads.
    internal static readonly HashSet<string> SoundLoggedMissingSurface = new HashSet<string>();
    internal static readonly Dictionary<string, int> SoundVariantCursor = new Dictionary<string, int>(StringComparer.Ordinal);

    static bool _loaded;
    static string _loadError;

    public static bool IsLoaded => _loaded;
    public static string LoadError => _loadError;
    public static int SequenceCount => BySequence.Count;
    public static int BindingCount { get; private set; }

    public static string FormatMissingTableError(string path) =>
        "AnimNotifyTable: missing notify table path=\"" + path + "\"";

    public static string FormatParseError(string path, int line, string detail) =>
        "AnimNotifyTable: parse error path=\"" + path + "\" line=" + line + " " + detail;

    public static void Load()
    {
        if (_loaded)
            return;
        LoadFrom(ResolveDefaultText(), DefaultPath());
    }

    public static void LoadFrom(string text, string pathForErrors)
    {
        BySequence.Clear();
        ByMeshSequence.Clear();
        AnimationsBySequence.Clear();
        SequencesByAnimation.Clear();
        SequenceNames.Clear();
        SequenceClocks.Clear();
        SequenceClockAnimations.Clear();
        _sequencesLoaded = false;
        BindingCount = 0;
        SoundLoggedMissingSurface.Clear();
        SoundVariantCursor.Clear();
        _loadError = null;
        _loaded = true;

        if (string.IsNullOrEmpty(text))
        {
            _loadError = FormatMissingTableError(pathForErrors);
            Log(_loadError);
            return;
        }

        int lineNo = 0;
        using (var reader = new StringReader(text))
        {
            string header = reader.ReadLine();
            lineNo++;
            if (header == null)
            {
                _loadError = FormatMissingTableError(pathForErrors);
                Log(_loadError);
                return;
            }

            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;
                if (!TryParseRow(line, pathForErrors, lineNo, out AnimNotifyBinding binding))
                    continue;
                BindingCount++;
                SequenceNames.Add(binding.Sequence);
                NoteOwner(binding.Animation, binding.Sequence);
                Add(BySequence, binding.Sequence, binding);
                Add(ByMeshSequence, binding.Animation + "\0" + binding.Sequence, binding);
            }
        }

        ApplyStandardStepArrays(pathForErrors);
    }

    /// <summary>
    /// [agent 1] Player walk/run clips author their footstep as an AnimNotify_Sound with NO sound: the sound comes
    /// from the native <c>GetSound(PMoveType, L2PawnSoundType)</c> (AnimNotify_Sound.uc) which reads the pawn's
    /// Default/Grass/Water Walk/Run Sound[3] arrays. The dump carries those arrays only on the rows that also name a
    /// wave (surface_step=1, 834 rows, one identical set). The 388 empty rows had nothing to play, so the player
    /// ran in silence. The one canonical set is bound to the empty rows here, once, at load. No canonical set in a
    /// table that has empty walk/run rows is an error.
    /// </summary>
    static void ApplyStandardStepArrays(string pathForErrors)
    {
        IReadOnlyDictionary<string, string[]> canonical = FindCanonicalStepArrays();
        int unresolved = 0;
        foreach (var kv in BySequence)
            unresolved += ReplaceEmptyStepRows(kv.Value, canonical);
        foreach (var kv in ByMeshSequence)
            ReplaceEmptyStepRows(kv.Value, canonical);

        if (unresolved > 0 && canonical == null)
        {
            Log("AnimNotifyTable: " + unresolved + " empty walk/run footstep notifies but no surface_step=1 row carries "
                + "the Walk/Run Sound arrays path=\"" + pathForErrors + "\"");
        }
    }

    public static bool IsEmptyStepRow(AnimNotifyBinding b)
    {
        return b != null
            && b.ClassName == "AnimNotify_Sound"
            && !b.SurfaceStep
            && string.IsNullOrEmpty(b.SoundRef)
            && IsWalkOrRunSequence(b.Sequence);
    }

    public static bool IsWalkOrRunSequence(string sequence)
    {
        if (string.IsNullOrEmpty(sequence))
            return false;
        return sequence.StartsWith("walk", StringComparison.OrdinalIgnoreCase)
            || sequence.StartsWith("run", StringComparison.OrdinalIgnoreCase);
    }

    static IReadOnlyDictionary<string, string[]> FindCanonicalStepArrays()
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var firsts = new Dictionary<string, IReadOnlyDictionary<string, string[]>>(StringComparer.Ordinal);
        foreach (var kv in BySequence)
        {
            for (int i = 0; i < kv.Value.Count; i++)
            {
                AnimNotifyBinding b = kv.Value[i];
                if (!b.SurfaceStep || b.SurfaceArrays == null || b.SurfaceArrays.Count == 0)
                    continue;
                string sig = StepSignature(b.SurfaceArrays);
                counts.TryGetValue(sig, out int n);
                counts[sig] = n + 1;
                if (!firsts.ContainsKey(sig))
                    firsts[sig] = b.SurfaceArrays;
            }
        }

        string best = null;
        int bestN = 0;
        foreach (var kv in counts)
        {
            if (kv.Value > bestN || (kv.Value == bestN && string.CompareOrdinal(kv.Key, best) < 0))
            {
                best = kv.Key;
                bestN = kv.Value;
            }
        }

        return best == null ? null : firsts[best];
    }

    static string StepSignature(IReadOnlyDictionary<string, string[]> arrays)
    {
        var keys = new List<string>(arrays.Keys);
        keys.Sort(StringComparer.OrdinalIgnoreCase);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < keys.Count; i++)
            sb.Append(keys[i]).Append('=').Append(string.Join(",", arrays[keys[i]])).Append(';');
        return sb.ToString();
    }

    static int ReplaceEmptyStepRows(List<AnimNotifyBinding> list, IReadOnlyDictionary<string, string[]> canonical)
    {
        int empties = 0;
        for (int i = 0; i < list.Count; i++)
        {
            AnimNotifyBinding b = list[i];
            if (!IsEmptyStepRow(b))
                continue;
            empties++;
            if (canonical == null)
                continue;
            list[i] = new AnimNotifyBinding(
                b.Package, b.Animation, b.Sequence, b.Time, b.ClassName, b.NotifyName, b.Function,
                b.Volume, b.Radius, b.Sound, b.SoundRef, true, canonical, b.FrameCount, b.Rate, b.Random);
        }

        return empties;
    }

    public static bool TryGetBySequence(string sequence, out IReadOnlyList<AnimNotifyBinding> bindings)
    {
        EnsureLoaded();
        if (!string.IsNullOrEmpty(sequence) && BySequence.TryGetValue(sequence, out List<AnimNotifyBinding> list))
        {
            bindings = list;
            return list.Count > 0;
        }

        bindings = Array.Empty<AnimNotifyBinding>();
        return false;
    }

    public static bool TryGetByMeshSequence(string animation, string sequence, out IReadOnlyList<AnimNotifyBinding> bindings)
    {
        EnsureLoaded();
        if (!string.IsNullOrEmpty(animation) && !string.IsNullOrEmpty(sequence)
            && ByMeshSequence.TryGetValue(animation + "\0" + sequence, out List<AnimNotifyBinding> list))
        {
            bindings = list;
            return list.Count > 0;
        }

        bindings = Array.Empty<AnimNotifyBinding>();
        return false;
    }

    public static bool TryGetAnimations(string sequence, out IReadOnlyList<string> animations)
    {
        EnsureLoaded();
        if (!string.IsNullOrEmpty(sequence)
            && AnimationsBySequence.TryGetValue(sequence, out List<string> list)
            && list.Count > 0)
        {
            animations = list;
            return true;
        }

        animations = Array.Empty<string>();
        return false;
    }

    public static bool AnimationHasSequence(string animation, string sequence)
    {
        EnsureLoaded();
        return !string.IsNullOrEmpty(animation)
            && !string.IsNullOrEmpty(sequence)
            && SequencesByAnimation.TryGetValue(animation, out HashSet<string> seqs)
            && seqs.Contains(sequence);
    }

    public static bool HasAnimation(string animation)
    {
        EnsureLoaded();
        return !string.IsNullOrEmpty(animation) && SequencesByAnimation.ContainsKey(animation);
    }

    /// <summary>
    /// Returns the MeshAnimation key as stored in the notify table (official casing).
    /// </summary>
    public static bool TryCanonicalAnimation(string animation, out string canonical)
    {
        EnsureLoaded();
        canonical = null;
        if (string.IsNullOrEmpty(animation) || !SequencesByAnimation.ContainsKey(animation))
            return false;
        foreach (KeyValuePair<string, HashSet<string>> pair in SequencesByAnimation)
        {
            if (pair.Key.Equals(animation, StringComparison.OrdinalIgnoreCase))
            {
                canonical = pair.Key;
                return true;
            }
        }

        return false;
    }

    /// <summary>Notify-table sequence spelling for a MeshAnimation (e.g. clip <c>walk_1HS</c> → <c>Walk_1HS</c>).</summary>
    public static bool TryCanonicalSequenceForAnimation(string animation, string sequence, out string canonical)
    {
        EnsureLoaded();
        canonical = null;
        if (string.IsNullOrEmpty(animation) || string.IsNullOrEmpty(sequence))
            return false;
        if (!SequencesByAnimation.TryGetValue(animation, out HashSet<string> seqs))
            return false;
        foreach (string stored in seqs)
        {
            if (stored.Equals(sequence, StringComparison.OrdinalIgnoreCase))
            {
                canonical = stored;
                return true;
            }
        }

        return false;
    }

    /// <summary>Notify-table sequence spelling when only the sequence name is known.</summary>
    public static bool TryCanonicalSequence(string sequence, out string canonical)
    {
        EnsureLoaded();
        canonical = null;
        if (string.IsNullOrEmpty(sequence))
            return false;
        foreach (string stored in SequenceNames)
        {
            if (stored.Equals(sequence, StringComparison.OrdinalIgnoreCase))
            {
                canonical = stored;
                return true;
            }
        }

        return false;
    }

    static void EnsureSequencesLoaded()
    {
        if (_sequencesLoaded)
            return;
        _sequencesLoaded = true;
        SequenceClocks.Clear();
        SequenceClockAnimations.Clear();

        string text = SequencesTextOverride != null
            ? SequencesTextOverride()
            : (File.Exists(DefaultSequencesPath()) ? File.ReadAllText(DefaultSequencesPath()) : null);
        if (string.IsNullOrEmpty(text))
            return;

        using var reader = new StringReader(text);
        string header = reader.ReadLine();
        if (header == null)
            return;

        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('	');
            if (cols.Length < 6)
                continue;
            string anim = cols[1].Trim();
            string seq = cols[2].Trim();
            if (anim.Length == 0 || seq.Length == 0)
                continue;
            if (!int.TryParse(cols[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames))
                continue;
            if (!float.TryParse(cols[5].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float rate))
                continue;
            if (frames <= 0 || rate <= 0f)
                continue;
            SequenceClocks[anim + " " + seq] = new SequenceClock(anim, seq, frames, rate);
            if (!SequenceClockAnimations.ContainsKey(anim))
                SequenceClockAnimations[anim] = anim;
        }
    }

    static string DefaultSequencesPath() =>
        Path.Combine(Application.streamingAssetsPath, SequencesRelativePath);

    /// <summary>
    /// Official sequence frames &amp; rate: reads notify rows first, then falls back to anim-sequences.tsv
    /// so official walk/run sequences without AnimNotify rows still provide their exact UE2 cycle clock.
    /// </summary>
    public static bool TryGetSequenceClock(string animation, string sequence, out int frameCount, out float rate)
    {
        frameCount = 0;
        rate = 0f;
        if (string.IsNullOrEmpty(animation) || string.IsNullOrEmpty(sequence))
            return false;

        if (TryGetByMeshSequence(animation, sequence, out IReadOnlyList<AnimNotifyBinding> bindings)
            && bindings.Count > 0
            && bindings[0].FrameCount > 0
            && bindings[0].Rate > 0f)
        {
            frameCount = bindings[0].FrameCount;
            rate = bindings[0].Rate;
            return true;
        }

        EnsureSequencesLoaded();
        if (SequenceClocks.TryGetValue(animation + " " + sequence, out SequenceClock clock))
        {
            frameCount = clock.FrameCount;
            rate = clock.Rate;
            return true;
        }

        return false;
    }

    public static bool TryCanonicalAnimationAny(string animation, out string canonical)
    {
        if (TryCanonicalAnimation(animation, out canonical))
            return true;
        EnsureSequencesLoaded();
        if (!string.IsNullOrEmpty(animation) && SequenceClockAnimations.TryGetValue(animation, out canonical))
            return true;
        canonical = null;
        return false;
    }

    public static bool TryCanonicalSequenceInClockTable(
        string animation,
        string sequence,
        out string canonicalAnimation,
        out string canonicalSequence)
    {
        canonicalAnimation = null;
        canonicalSequence = null;
        if (string.IsNullOrEmpty(animation) || string.IsNullOrEmpty(sequence))
            return false;
        EnsureSequencesLoaded();
        if (SequenceClocks.TryGetValue(animation + " " + sequence, out SequenceClock clock))
        {
            canonicalAnimation = clock.Animation;
            canonicalSequence = clock.Sequence;
            return true;
        }

        return false;
    }

    public static bool HasSequence(string sequence)
    {
        EnsureLoaded();
        return !string.IsNullOrEmpty(sequence) && SequenceNames.Contains(sequence);
    }

    public static IEnumerable<string> SequenceKeys
    {
        get
        {
            EnsureLoaded();
            return SequenceNames;
        }
    }

    static void EnsureLoaded()
    {
        if (!_loaded)
            Load();
    }

    static void NoteOwner(string animation, string sequence)
    {
        if (!AnimationsBySequence.TryGetValue(sequence, out List<string> owners))
        {
            owners = new List<string>();
            AnimationsBySequence[sequence] = owners;
        }

        for (int i = 0; i < owners.Count; i++)
        {
            if (string.Equals(owners[i], animation, StringComparison.OrdinalIgnoreCase))
                return;
        }

        owners.Add(animation);
        if (!SequencesByAnimation.TryGetValue(animation, out HashSet<string> seqs))
        {
            seqs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SequencesByAnimation[animation] = seqs;
        }

        seqs.Add(sequence);
    }

    static void Add(Dictionary<string, List<AnimNotifyBinding>> map, string key, AnimNotifyBinding binding)
    {
        if (!map.TryGetValue(key, out List<AnimNotifyBinding> list))
        {
            list = new List<AnimNotifyBinding>();
            map[key] = list;
        }
        list.Add(binding);
    }

    static bool TryParseRow(string line, string path, int lineNo, out AnimNotifyBinding binding)
    {
        binding = null;
        string[] cols = line.Split('\t');
        if (cols.Length < 12)
        {
            Log(FormatParseError(path, lineNo, "expected 12+ columns, got " + cols.Length));
            return false;
        }

        if (!float.TryParse(cols[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
        {
            Log(FormatParseError(path, lineNo, "invalid time=\"" + cols[3] + "\" sequence=\"" + cols[2] + "\""));
            return false;
        }

        string soundRef = cols[9];
        string sound = SoundStem(soundRef);
        bool surfaceStep = cols[11] == "1";
        float volume = ParseAuthoredFloat(cols[7], path, lineNo, "volume", cols[2]);
        float radius = ParseAuthoredFloat(cols[8], path, lineNo, "radius", cols[2]);
        Dictionary<string, string[]> arrays = surfaceStep ? ParseSurfaceArrays(cols[10]) : null;
        int frameCount = 0;
        float rate = 0f;
        if (cols.Length > 12)
            int.TryParse(cols[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out frameCount);
        if (cols.Length > 13)
            float.TryParse(cols[13], NumberStyles.Float, CultureInfo.InvariantCulture, out rate);

        if (!TryParseRandom(cols, path, lineNo, out int random))
            return false;

        binding = new AnimNotifyBinding(
            cols[0], cols[1], cols[2], time, cols[4], cols[5], cols[6],
            volume, radius, sound, soundRef, surfaceStep, arrays, frameCount, rate, random);
        return true;
    }

    /// <summary>Column 14 (<c>random</c>): AnimNotify_Sound and AnimNotify_AttackVoice author it on every row; any other class has none.</summary>
    static bool TryParseRandom(string[] cols, string path, int lineNo, out int random)
    {
        random = AnimNotifyBinding.NoRandom;
        string cls = cols[4];
        if (cls != "AnimNotify_Sound" && cls != "AnimNotify_AttackVoice")
            return true;
        // A notify object the dump never exported (4 saber_toothed_tigers rows) has no volume, radius, sound or
        // random at all; it cannot play and AnimNotifyPlayback already names it when it is crossed.
        if (string.IsNullOrEmpty(cols[7]) && string.IsNullOrEmpty(cols[8]) && string.IsNullOrEmpty(cols[9]))
            return true;
        string raw = cols.Length > RandomColumn ? cols[RandomColumn] : string.Empty;
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out random) || random < 0)
        {
            random = AnimNotifyBinding.NoRandom;
            Log(FormatParseError(path, lineNo, "missing or invalid random=\"" + raw + "\" class=" + cls
                + " notify=" + cols[5] + " sequence=\"" + cols[2] + "\" (regenerate with tools/interlude-extract/build_world_sound_gap.py)"));
            return false;
        }

        return true;
    }

    const int RandomColumn = 14;

    public static string SoundStem(string soundRef)
    {
        if (string.IsNullOrEmpty(soundRef))
            return string.Empty;
        int colon = soundRef.LastIndexOf(':');
        return colon >= 0 && colon < soundRef.Length - 1 ? soundRef.Substring(colon + 1) : soundRef;
    }

    public static Dictionary<string, string[]> ParseSurfaceArrays(string packed)
    {
        var arrays = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(packed))
            return arrays;

        var bags = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string[] parts = packed.Split(';');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            int eq = part.IndexOf('=');
            if (eq <= 0)
                continue;
            string key = part.Substring(0, eq);
            string value = part.Substring(eq + 1);
            int bracket = key.IndexOf('[');
            if (bracket > 0)
                key = key.Substring(0, bracket);
            if (string.Equals(key, "Sound", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!bags.TryGetValue(key, out List<string> list))
            {
                list = new List<string>(3);
                bags[key] = list;
            }
            if (!string.IsNullOrEmpty(value))
                list.Add(value);
        }

        foreach (var kv in bags)
            arrays[kv.Key] = kv.Value.ToArray();
        return arrays;
    }

    static float ParseAuthoredFloat(string raw, string path, int lineNo, string column, string sequence)
    {
        if (string.IsNullOrEmpty(raw))
            return float.NaN;
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
            return v;
        Log(FormatParseError(path, lineNo, "invalid " + column + "=\"" + raw + "\" sequence=\"" + sequence + "\""));
        return float.NaN;
    }

    static string DefaultPath() =>
        Path.Combine(Application.streamingAssetsPath, RelativePath);

    static string ResolveDefaultText()
    {
        if (TextOverride != null)
            return TextOverride();
        string path = DefaultPath();
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    static void Log(string message)
    {
        ErrorLogged?.Invoke(message);
        Debug.LogError(message);
    }
}
