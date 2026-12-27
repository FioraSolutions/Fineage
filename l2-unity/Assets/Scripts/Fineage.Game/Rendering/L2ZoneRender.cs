using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Active-tile ZoneInfo fog and NSun/NMoon radius ratio.
/// The catalog is the derived zone-render table. A missing map, actor, or property is logged.
/// SkyZoneInfo.TexUPanSpeed/VPanSpeed are probed here as authored data; the renderer only
/// applies them to PF_AutoUPan/PF_AutoVPan surfaces, and L2's fake-backdrop cloud sheet is
/// not one (it pans through its TexPanner modifier instead).
/// </summary>
public static class L2ZoneRender
{
    public const string RelativePath = "Data/Meta/World/zone-render.tsv";

    static L2ZoneRenderTable _table;
    static bool _loadAttempted;
    static string _active;
    static bool _hasFog;
    static L2ZoneRenderTable.DistanceFog _fog;
    static float _sunScale = 1f;
    static float _moonScale = 1f;
    static readonly HashSet<string> _logged = new HashSet<string>(StringComparer.Ordinal);

    public static string ActiveMap => _active;

    public static void SetActiveMap(string map)
    {
        if (string.Equals(_active, map, StringComparison.OrdinalIgnoreCase))
            return;
        _active = map;
        if (string.IsNullOrEmpty(map))
            return;
        EnsureTable();
        var errors = new List<string>();
        if (_table == null)
        {
            _hasFog = false;
            _sunScale = 1f;
            _moonScale = 1f;
            return;
        }
        _hasFog = _table.TryDistanceFog(map, out _fog, errors);
        _sunScale = _table.BodyRadiusScale(map, "NSun", errors);
        _moonScale = _table.BodyRadiusScale(map, "NMoon", errors);
        for (int i = 0; i < errors.Count; i++)
            LogOnce(errors[i]);
        ReportFlares(map);
    }

    public static bool TryActiveFog(out L2ZoneRenderTable.DistanceFog fog)
    {
        fog = _fog;
        return !string.IsNullOrEmpty(_active) && _hasFog;
    }

    public static float ActiveBodyRadiusScale(string actorClass)
    {
        if (string.IsNullOrEmpty(_active))
            return 1f;
        if (actorClass == "NMoon")
            return _moonScale;
        if (actorClass == "NSun")
            return _sunScale;
        return 1f;
    }

    static void EnsureTable()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
        {
            LogOnce("[ZoneFog] zone catalog missing " + path);
            return;
        }
        var errors = new List<string>();
        _table = L2ZoneRenderTable.Parse(File.ReadAllText(path), errors);
        for (int i = 0; i < errors.Count; i++)
            LogOnce(errors[i]);
    }

    static void ReportFlares(string map)
    {
        string[] flares = _table.LensFlares(map);
        for (int i = 0; i < flares.Length; i++)
        {
            string name = flares[i];
            if (string.IsNullOrEmpty(name) || !_logged.Add("flare:" + name))
                continue;
            string resource = L2InterludeTextureResources.ResourcesPath(name);
            if (Resources.Load<Texture>(resource) != null)
                continue;
            Debug.LogError("[ZoneFog] SkyZoneInfo " + map + " LensFlare texture " + name + " missing");
        }
    }

    static void LogOnce(string message)
    {
        if (string.IsNullOrEmpty(message) || !_logged.Add(message))
            return;
        Debug.LogError(message);
    }

    /// <summary>EditMode tests: isolate LogOnce / active-map state between fixtures.</summary>
    public static void ResetForEditModeTests()
    {
        _logged.Clear();
        _active = null;
        _hasFog = false;
        _sunScale = 1f;
        _moonScale = 1f;
    }
}
