#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Shield_L_Bone samples from FShaman Run_1HS on origin/dev (10-key curve + loop at clip end).
/// </summary>
public static class ShieldFShamanRunOriginDevFixture
{
    public const string FixtureAssetPath =
        "Assets/Tests/EditMode/Fixtures/shield-locomotion-fshaman-run-origin-dev.json";

    public sealed class Sample
    {
        public float time;
        public Quaternion rotation;
    }

    static List<Sample> _samples;

    public static bool TryGetSamples(out List<Sample> samples)
    {
        EnsureLoaded();
        samples = _samples;
        return _samples != null && _samples.Count > 0;
    }

    static void EnsureLoaded()
    {
        if (_samples != null)
            return;

        string disk = Path.Combine(Application.dataPath, "..", FixtureAssetPath).Replace('\\', '/');
        if (!File.Exists(disk))
        {
            Debug.LogError("[ShieldFShamanRunOriginDevFixture] missing: " + FixtureAssetPath);
            _samples = new List<Sample>();
            return;
        }

        JObject root = JObject.Parse(File.ReadAllText(disk));
        JArray arr = root["samples"] as JArray;
        _samples = new List<Sample>(arr?.Count ?? 0);
        if (arr == null)
            return;

        foreach (JToken tok in arr)
        {
            if (tok is not JObject o)
                continue;
            var q = o["rotation"] as JObject;
            if (q == null)
                continue;
            _samples.Add(
                new Sample
                {
                    time = o.Value<float>("time"),
                    rotation = new Quaternion(
                        q.Value<float>("x"),
                        q.Value<float>("y"),
                        q.Value<float>("z"),
                        q.Value<float>("w")),
                });
        }
    }
}
#endif