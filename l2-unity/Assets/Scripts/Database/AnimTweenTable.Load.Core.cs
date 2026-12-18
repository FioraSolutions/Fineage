using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed partial class AnimTweenTable
{
    public void Initialize()
    {
        _byMeshSequence.Clear();
        _bySequence.Clear();
        _byFamily.Clear();
        _rateByMeshSequence.Clear();
        _rateBySequence.Clear();
        _framesByMeshSequence.Clear();
        _sequencesByMesh.Clear();

        string dataPath = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(dataPath))
        {
            // Debug.LogWarning("File not found: " + dataPath);
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath))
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

                // SpAtk rows often leave tween col blank in Interlude exports; still index the sequence.
                IndexSequenceRow(mesh, sequence);

                // Frame count (AnimTween col "frames") is kept even for rows with an empty tween column:
                // posture sequences (Sit / SitWait / Stand) carry no tween but their (frames-1)/30 is the
                // retail wall-clock length (#2423).
                if (int.TryParse(cols[3], System.Globalization.NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames) && frames > 0)
                {
                    string framesKey = mesh + "\0" + sequence;
                    if (!_framesByMeshSequence.ContainsKey(framesKey))
                        _framesByMeshSequence.Add(framesKey, frames);
                }

                string tweenText = cols.Length > 6 ? cols[6] : null;
                if (string.IsNullOrWhiteSpace(tweenText)
                    || !float.TryParse(tweenText, NumberStyles.Float, CultureInfo.InvariantCulture, out float tween))
                    continue;

                _byMeshSequence[mesh + "\0" + sequence] = tween;
                if (!_bySequence.ContainsKey(sequence))
                    _bySequence.Add(sequence, tween);

                // Store the sequence source rate (30/24/15…) so locomotion can scale
                // the 24 fps Unity clip by rate/24.
                if (float.TryParse(cols[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float rate) && rate > 0f)
                {
                    string key = mesh + "\0" + sequence;
                    if (!_rateByMeshSequence.ContainsKey(key))
                        _rateByMeshSequence.Add(key, rate);
                    if (!_rateBySequence.ContainsKey(sequence))
                        _rateBySequence.Add(sequence, rate);
                }

                string family = FamilyOf(sequence);
                if (family != null && !_byFamily.ContainsKey(family))
                    _byFamily.Add(family, tween);
            }
        }

        // Debug.Log("Successfully imported " + _byMeshSequence.Count + " animation tween(s)");
    }
}
