using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Committed <c>env-wind.ini</c> (<c>Env.int</c> [WIND]) for TerrainInfo deco grass:
/// Direction, Speed, Accel, and <c>DefaultWind</c>.
/// </summary>
public static class L2DecoGrassWindEnv
{
    public sealed class Snapshot
    {
        public bool Valid;
        public Vector2 Direction;
        public float Speed;
        public float Accel;
        public bool DefaultWind;
    }

    static bool _loaded;
    static Snapshot _snapshot = new Snapshot();

    public static Snapshot Current
    {
        get
        {
            EnsureLoaded();
            return _snapshot;
        }
    }

    public static bool TryGetLoaded(out Snapshot snapshot)
    {
        EnsureLoaded();
        snapshot = _snapshot;
        return _snapshot.Valid;
    }

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _snapshot = new Snapshot();
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[DecoGrassWind] env wind missing at " + path + "; deco grass wind disabled");
            return;
        }

        string text = File.ReadAllText(path);
        if (!TryParse(text, path, out Snapshot parsed))
            return;
        _snapshot = parsed;
        _snapshot.Valid = true;
    }

    public static bool TryParse(string text, string source, out Snapshot snapshot)
    {
        snapshot = new Snapshot();
        if (!L2StaticMeshSwayData.TryParseWindDirection(text, source, out Vector3 ueDir))
            return false;

        snapshot.Direction = new Vector2(ueDir.x, ueDir.y);
        if (!TryParseWindScalars(text, source, out float speed, out float accel, out bool defaultWind))
            return false;

        snapshot.Speed = speed;
        snapshot.Accel = accel;
        snapshot.DefaultWind = defaultWind;
        return true;
    }

    static bool TryParseWindScalars(string text, string source, out float speed, out float accel, out bool defaultWind)
    {
        speed = 0f;
        accel = 0f;
        defaultWind = false;
        bool inWind = false;
        bool haveSpeed = false;
        bool haveAccel = false;
        bool haveDefault = false;

        string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                continue;
            if (line[0] == '[')
            {
                inWind = string.Equals(line, "[WIND]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inWind)
                continue;

            if (line.StartsWith("Speed=", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryPositiveFloat(line.Substring("Speed=".Length), out speed))
                {
                    Debug.LogError("[DecoGrassWind] unparseable Speed in " + source + ":" + (i + 1));
                    return false;
                }
                haveSpeed = true;
                continue;
            }

            if (line.StartsWith("Accel=", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryPositiveFloat(line.Substring("Accel=".Length), out accel))
                {
                    Debug.LogError("[DecoGrassWind] unparseable Accel in " + source + ":" + (i + 1));
                    return false;
                }
                haveAccel = true;
                continue;
            }

            if (line.StartsWith("DefaultWind=", StringComparison.OrdinalIgnoreCase))
            {
                string body = line.Substring("DefaultWind=".Length).Trim();
                if (string.Equals(body, "true", StringComparison.OrdinalIgnoreCase))
                    defaultWind = true;
                else if (string.Equals(body, "false", StringComparison.OrdinalIgnoreCase))
                    defaultWind = false;
                else
                {
                    Debug.LogError("[DecoGrassWind] unparseable DefaultWind in " + source + ":" + (i + 1));
                    return false;
                }
                haveDefault = true;
            }
        }

        if (!haveSpeed)
        {
            Debug.LogError("[DecoGrassWind] " + source + " has no [WIND] Speed");
            return false;
        }

        if (!haveAccel)
        {
            Debug.LogError("[DecoGrassWind] " + source + " has no [WIND] Accel");
            return false;
        }

        if (!haveDefault)
        {
            Debug.LogError("[DecoGrassWind] " + source + " has no [WIND] DefaultWind");
            return false;
        }

        return true;
    }

    static bool TryPositiveFloat(string raw, out float value)
    {
        value = 0f;
        if (!float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return false;
        return value > 0f && !float.IsInfinity(value);
    }
}