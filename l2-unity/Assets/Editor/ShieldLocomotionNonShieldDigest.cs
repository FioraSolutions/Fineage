#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>SHA256 of each 1HS walk/run clip YAML with Shield_L_Bone rotation curves removed (origin/dev baseline).</summary>
public static class ShieldLocomotionNonShieldDigest
{
    public const string FixtureAssetPath =
        "Assets/Tests/EditMode/Fixtures/shield-locomotion-dev-non-shield-digest.json";

    static Dictionary<string, string> _digests;
    static Dictionary<string, CurveTrailerCounts> _curveTrailerCounts;

    public readonly struct CurveTrailerCounts
    {
        public readonly int PreInfinity;
        public readonly int PostInfinity;
        public readonly int RotationOrder;

        public CurveTrailerCounts(int preInfinity, int postInfinity, int rotationOrder)
        {
            PreInfinity = preInfinity;
            PostInfinity = postInfinity;
            RotationOrder = rotationOrder;
        }
    }

    public static bool TryGetExpectedDigest(string clipAssetPath, out string sha256)
    {
        EnsureLoaded();
        string key = ShieldRetailLocomotionFixture.NormalizeAssetPath(clipAssetPath);
        if (_digests != null && _digests.TryGetValue(key, out sha256))
            return true;
        sha256 = null;
        return false;
    }

    public static bool TryGetExpectedCurveTrailerCounts(string clipAssetPath, out CurveTrailerCounts counts)
    {
        EnsureLoaded();
        string key = ShieldRetailLocomotionFixture.NormalizeAssetPath(clipAssetPath);
        if (_curveTrailerCounts != null && _curveTrailerCounts.TryGetValue(key, out counts))
            return true;
        counts = default;
        return false;
    }

    public static void EnsureLoaded()
    {
        if (_digests != null)
            return;

        _digests = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _curveTrailerCounts = new Dictionary<string, CurveTrailerCounts>(StringComparer.OrdinalIgnoreCase);
        string disk = Path.Combine(Application.dataPath, "..", FixtureAssetPath).Replace('\\', '/');
        if (!File.Exists(disk))
        {
            Debug.LogError("[ShieldLocomotionNonShieldDigest] missing " + FixtureAssetPath);
            return;
        }

        JObject root = JObject.Parse(File.ReadAllText(disk));
        if (root["digests"] is not JObject digests)
            return;

        foreach (var prop in digests.Properties())
            _digests[prop.Name] = prop.Value?.Value<string>();

        if (root["curveTrailerCounts"] is JObject trailerCounts)
        {
            foreach (var prop in trailerCounts.Properties())
            {
                if (prop.Value is not JObject row)
                    continue;
                _curveTrailerCounts[prop.Name] = new CurveTrailerCounts(
                    row["m_PreInfinity"]?.Value<int>() ?? 0,
                    row["m_PostInfinity"]?.Value<int>() ?? 0,
                    row["m_RotationOrder"]?.Value<int>() ?? 0);
            }
        }
    }

    public static CurveTrailerCounts CountCurveTrailers(string animYaml)
    {
        if (string.IsNullOrEmpty(animYaml))
            return default;

        int pre = 0;
        int post = 0;
        int rot = 0;
        foreach (string line in animYaml.Replace("\r\n", "\n").Split('\n'))
        {
            if (line == "      m_PreInfinity: 2")
                pre++;
            else if (line == "      m_PostInfinity: 2")
                post++;
            else if (line == "      m_RotationOrder: 4")
                rot++;
        }

        return new CurveTrailerCounts(pre, post, rot);
    }

    public static string DigestExcludingShieldRotation(string animYaml, string shieldBonePath)
    {
        if (string.IsNullOrEmpty(animYaml))
            return Sha256(string.Empty);
        string stripped = StripNativeShieldRotation(animYaml, shieldBonePath);
        stripped = StripEditorShieldRotation(stripped, shieldBonePath);
        return Sha256(stripped);
    }

    static string Sha256(string text)
    {
        byte[] hash;
        using (var sha = SHA256.Create())
            hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
        var sb = new StringBuilder(hash.Length * 2);
        for (int i = 0; i < hash.Length; i++)
            sb.Append(hash[i].ToString("x2"));
        return sb.ToString();
    }

    static string StripNativeShieldRotation(string yaml, string bonePath)
    {
        string[] lines = yaml.Replace("\r\n", "\n").Split('\n');
        var outLines = new List<string>(lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line == "  - curve:")
            {
                int j = i + 1;
                string pathVal = null;
                while (j < lines.Length)
                {
                    if (lines[j].StartsWith("    path: ", StringComparison.Ordinal))
                    {
                        pathVal = lines[j].Substring("    path: ".Length).Trim();
                        j++;
                        break;
                    }
                    if (lines[j] == "  - curve:" || lines[j].StartsWith("  m_Compressed:", StringComparison.Ordinal))
                        break;
                    j++;
                }
                if (pathVal == bonePath)
                {
                    i = j;
                    continue;
                }
            }
            outLines.Add(line);
        }

        return string.Join("\n", outLines) + (yaml.EndsWith("\n", StringComparison.Ordinal) ? "\n" : string.Empty);
    }

    static string StripEditorShieldRotation(string yaml, string bonePath)
    {
        string[] lines = yaml.Replace("\r\n", "\n").Split('\n');
        var outLines = new List<string>(lines.Length);
        string pathMarker = "    path: " + bonePath;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("    attribute: m_LocalRotation.", StringComparison.Ordinal)
                && i + 1 < lines.Length
                && lines[i + 1] == pathMarker)
            {
                while (outLines.Count > 0 && outLines[outLines.Count - 1] != "  - serializedVersion: 2")
                    outLines.RemoveAt(outLines.Count - 1);
                i += 2;
                while (i < lines.Length && lines[i] != "  - serializedVersion: 2" && lines[i] != "  m_EulerEditorCurves:")
                    i++;
                i--;
                continue;
            }
            outLines.Add(lines[i]);
        }

        return string.Join("\n", outLines) + (yaml.EndsWith("\n", StringComparison.Ordinal) ? "\n" : string.Empty);
    }
}
#endif