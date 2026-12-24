using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed partial class AnimTweenTable
{
    sealed class ParsedAnimTween
    {
        public Dictionary<string, float> ByMeshSequence =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, float> BySequence =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, float> ByFamily =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, float> RateByMeshSequence =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, float> RateBySequence =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> FramesByMeshSequence =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<string>> SequencesByMesh =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    }

    public IEnumerator InitializeAsync()
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, RelativePath);
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            ParseText,
            ApplyParsed);
    }

    public void Initialize()
    {
        ClearTables();
        string dataPath = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(dataPath))
            return;
        ApplyParsed(ParseText(File.ReadAllText(dataPath)));
    }

    internal int MeshSequenceCountForTests => _byMeshSequence.Count;

    void ClearTables()
    {
        _byMeshSequence.Clear();
        _bySequence.Clear();
        _byFamily.Clear();
        _rateByMeshSequence.Clear();
        _rateBySequence.Clear();
        _framesByMeshSequence.Clear();
        _sequencesByMesh.Clear();
    }

    static ParsedAnimTween ParseText(string text)
    {
        var parsed = new ParsedAnimTween();
        if (string.IsNullOrEmpty(text))
            return parsed;

        using (StringReader reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;
                if (line.StartsWith("package\t"))
                    continue;

                string[] cols = line.Split('\t');
                if (cols.Length < 7)
                    continue;

                string mesh = cols[1];
                string sequence = cols[2];
                if (string.IsNullOrEmpty(mesh) || string.IsNullOrEmpty(sequence))
                    continue;

                IndexSequenceRow(parsed, mesh, sequence);

                if (int.TryParse(
                        cols[3],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int frames)
                    && frames > 0)
                {
                    string framesKey = mesh + "\0" + sequence;
                    if (!parsed.FramesByMeshSequence.ContainsKey(framesKey))
                        parsed.FramesByMeshSequence.Add(framesKey, frames);
                }

                string tweenText = cols.Length > 6 ? cols[6] : null;
                if (string.IsNullOrWhiteSpace(tweenText)
                    || !float.TryParse(tweenText, NumberStyles.Float, CultureInfo.InvariantCulture, out float tween))
                    continue;

                parsed.ByMeshSequence[mesh + "\0" + sequence] = tween;
                if (!parsed.BySequence.ContainsKey(sequence))
                    parsed.BySequence.Add(sequence, tween);

                if (float.TryParse(cols[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float rate)
                    && rate > 0f)
                {
                    string key = mesh + "\0" + sequence;
                    if (!parsed.RateByMeshSequence.ContainsKey(key))
                        parsed.RateByMeshSequence.Add(key, rate);
                    if (!parsed.RateBySequence.ContainsKey(sequence))
                        parsed.RateBySequence.Add(sequence, rate);
                }

                string family = FamilyOf(sequence);
                if (family != null && !parsed.ByFamily.ContainsKey(family))
                    parsed.ByFamily.Add(family, tween);
            }
        }

        return parsed;
    }

    static void IndexSequenceRow(ParsedAnimTween parsed, string mesh, string sequence)
    {
        if (string.IsNullOrEmpty(mesh) || string.IsNullOrEmpty(sequence))
            return;
        if (!parsed.SequencesByMesh.TryGetValue(mesh, out List<string> list))
        {
            list = new List<string>();
            parsed.SequencesByMesh[mesh] = list;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], sequence, StringComparison.Ordinal))
                return;
        }

        list.Add(sequence);
    }

    void ApplyParsed(ParsedAnimTween parsed)
    {
        if (parsed == null)
            return;
        ClearTables();
        ReplaceDictionaryContents(parsed.ByMeshSequence, _byMeshSequence);
        ReplaceDictionaryContents(parsed.BySequence, _bySequence);
        ReplaceDictionaryContents(parsed.ByFamily, _byFamily);
        ReplaceDictionaryContents(parsed.RateByMeshSequence, _rateByMeshSequence);
        ReplaceDictionaryContents(parsed.RateBySequence, _rateBySequence);
        ReplaceDictionaryContents(parsed.FramesByMeshSequence, _framesByMeshSequence);
        foreach (KeyValuePair<string, List<string>> pair in parsed.SequencesByMesh)
            _sequencesByMesh[pair.Key] = pair.Value;
    }

    static void ReplaceDictionaryContents<TKey, TValue>(
        Dictionary<TKey, TValue> source,
        Dictionary<TKey, TValue> target)
    {
        if (source == null)
            return;
        foreach (KeyValuePair<TKey, TValue> pair in source)
            target[pair.Key] = pair.Value;
    }

    internal float? MeshSequenceTweenForTests(string mesh, string sequence)
    {
        string key = mesh + "\0" + sequence;
        return _byMeshSequence.TryGetValue(key, out float tween) ? tween : (float?)null;
    }
}