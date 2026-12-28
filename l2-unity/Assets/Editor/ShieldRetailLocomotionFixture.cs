#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Committed retail UKX Shield_L_Bone keys for 1HS walk/run, converted to Unity local space
/// (UKX local → Unity via x,y,-z,w). Source: Cruma UMeshAnimation.decodeMotion.
/// </summary>
public static class ShieldRetailLocomotionFixture
{
    public const string FixtureAssetPath =
        "Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json";

    public sealed class GaitHold
    {
        public string AssetPath;
        public int RetailKeyCount;
        public float[] KeyTimes;
        public Quaternion[] RetailKeys;
        public Quaternion[] UnityKeys;
        public float RetailVsWaitAngleDeg;
        public float UnityVsWaitAngleDeg;
    }

    public sealed class BodyHold
    {
        public string Family;
        public string Race;
        public string UkxPackage;
        public string WaitClipName;
        public Quaternion RetailWait;
        public Quaternion UnityWait;
        public Quaternion UnityWaitFromRetail;
        public float ConvertedWaitVsUnityWaitAngleDeg;
        public Dictionary<string, GaitHold> Gaits = new Dictionary<string, GaitHold>(StringComparer.OrdinalIgnoreCase);
    }

    static Dictionary<string, GaitHold> _byAssetPath;
    static Dictionary<string, BodyHold> _byRace;
    static int _loadedEpoch = -1;

    public static int PolicyEpochFromFixture()
    {
        EnsureLoaded();
        return _loadedEpoch;
    }

    public static bool TryGetGaitHold(string clipAssetPath, out GaitHold hold)
    {
        EnsureLoaded();
        if (_byAssetPath == null)
        {
            hold = null;
            return false;
        }

        string key = NormalizeAssetPath(clipAssetPath);
        return _byAssetPath.TryGetValue(key, out hold);
    }

    public static bool TryGetBody(string race, out BodyHold body)
    {
        EnsureLoaded();
        if (_byRace == null)
        {
            body = null;
            return false;
        }

        return _byRace.TryGetValue(race, out body);
    }

    public static void EnsureLoaded()
    {
        if (_byAssetPath != null)
            return;

        string disk = Path.Combine(Application.dataPath, "..", FixtureAssetPath).Replace('\\', '/');
        if (!File.Exists(disk))
        {
            Debug.LogError("[ShieldRetailLocomotionFixture] missing fixture: " + FixtureAssetPath);
            _byAssetPath = new Dictionary<string, GaitHold>(StringComparer.OrdinalIgnoreCase);
            _byRace = new Dictionary<string, BodyHold>(StringComparer.OrdinalIgnoreCase);
            return;
        }

        JObject root = JObject.Parse(File.ReadAllText(disk));
        _loadedEpoch = root.Value<int?>("policyEpoch") ?? 1;
        _byAssetPath = new Dictionary<string, GaitHold>(StringComparer.OrdinalIgnoreCase);
        _byRace = new Dictionary<string, BodyHold>(StringComparer.OrdinalIgnoreCase);

        if (root["bodies"] is not JArray bodies)
            return;

        foreach (JToken tok in bodies)
        {
            if (tok is not JObject b)
                continue;
            if (b["error"] != null)
                continue;

            var body = new BodyHold
            {
                Family = b.Value<string>("family"),
                Race = b.Value<string>("race"),
                UkxPackage = b.Value<string>("ukx"),
                WaitClipName = b.Value<string>("waitClip"),
                RetailWait = ReadQuat(b["retailWait"]),
                UnityWait = ReadQuat(b["unityWait"]),
                UnityWaitFromRetail = ReadQuat(b["unityWaitFromRetail"]),
                ConvertedWaitVsUnityWaitAngleDeg =
                    b.Value<float?>("convertedWaitVsUnityWaitAngleDeg") ?? 0f,
            };
            _byRace[body.Race] = body;

            if (b["gaits"] is not JObject gaits)
                continue;

            foreach (var prop in gaits.Properties())
            {
                if (prop.Value is not JObject g)
                    continue;
                if (g.Value<bool?>("missing") == true)
                    continue;

                string assetPath = g.Value<string>("assetPath");
                if (string.IsNullOrEmpty(assetPath))
                    continue;

                JArray unityKeys = g["unityKeys"] as JArray;
                JArray retailKeys = g["retailKeys"] as JArray;
                JArray frameTimes = g["retailFrameTimes"] as JArray;
                if (unityKeys == null || unityKeys.Count == 0)
                    continue;

                var quats = new Quaternion[unityKeys.Count];
                for (int i = 0; i < unityKeys.Count; i++)
                    quats[i] = ReadQuat(unityKeys[i]);

                Quaternion[] retailQuats = null;
                if (retailKeys != null && retailKeys.Count == unityKeys.Count)
                {
                    retailQuats = new Quaternion[retailKeys.Count];
                    for (int i = 0; i < retailKeys.Count; i++)
                        retailQuats[i] = ReadQuat(retailKeys[i]);
                }

                float[] times = null;
                if (frameTimes != null && frameTimes.Count == unityKeys.Count)
                {
                    times = new float[frameTimes.Count];
                    for (int i = 0; i < frameTimes.Count; i++)
                        times[i] = frameTimes[i].Value<float>();
                }

                var hold = new GaitHold
                {
                    AssetPath = NormalizeAssetPath(assetPath),
                    RetailKeyCount = g.Value<int?>("retailKeyCount") ?? unityKeys.Count,
                    KeyTimes = times,
                    RetailKeys = retailQuats,
                    UnityKeys = quats,
                    RetailVsWaitAngleDeg = g.Value<float?>("retailVsWaitAngleDeg") ?? 0f,
                    UnityVsWaitAngleDeg = g.Value<float?>("unityVsWaitAngleDeg") ?? 0f,
                };
                body.Gaits[prop.Name] = hold;
                _byAssetPath[hold.AssetPath] = hold;
            }
        }
    }

    public static string NormalizeAssetPath(string path) =>
        (path ?? string.Empty).Replace('\\', '/').Trim();

    static Quaternion ReadQuat(JToken tok)
    {
        if (tok is not JObject o)
            return Quaternion.identity;
        return new Quaternion(
            o.Value<float>("x"),
            o.Value<float>("y"),
            o.Value<float>("z"),
            o.Value<float>("w"));
    }
}
#endif