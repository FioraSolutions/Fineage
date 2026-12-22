using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Loads the skillgrp desc table, the skill-effect-placement table, and the effect-prefab index
/// once. Every cast asks this catalog; a missing file is an error, not a GlobalEffect guess.
/// </summary>
public static class SkillVisualRuntime
{
    const string Folder = "Data/Meta/SkillVisual";

    static SkillVisualCatalog _catalog;
    static Dictionary<string, string> _prefabs;
    static readonly Dictionary<string, BaseEffect> _loaded = new Dictionary<string, BaseEffect>(StringComparer.Ordinal);

    /// <summary>The loaded catalog; throws (naming the files) when the catalog data is missing or does not parse.</summary>
    public static SkillVisualCatalog Catalog()
    {
        EnsureLoaded();
        return _catalog;
    }

    public static float FlightSeconds(int skillId, int level)
    {
        SkillVisualCatalog catalog = Catalog();

        // Asset presence does not change the authored flying time.
        SkillVisualResolution resolution = catalog.Resolve(skillId, level, Present);
        ReportOfficialFlightGap(catalog, resolution);
        if (resolution.Status == SkillVisualStatus.None || resolution.Status == SkillVisualStatus.Unresolved)
            return 0f;
        return resolution.FlyingTime > 0f ? resolution.FlyingTime : 0f;
    }

    static readonly HashSet<string> _flightGapLogged = new HashSet<string>();

    /// <summary>
    /// Status.None or a zero flying time is a data error when skill.usk authored a flying shot.
    /// Skills with no flying row (Sonic Blaster 6) stay quiet.
    /// </summary>
    public static void ReportOfficialFlightGap(SkillVisualCatalog catalog, SkillVisualResolution resolution)
    {
        if (catalog == null || resolution == null)
            return;
        if (!catalog.HasOfficialFlyingPart(resolution.SkillId))
            return;
        if (resolution.Status != SkillVisualStatus.None && resolution.Status != SkillVisualStatus.Unresolved &&
            (resolution.FlyingTime > 0f || HasSpeedDerivedProjectileFlight(resolution)))
            return;

        string key = resolution.SkillId + "@" + resolution.Level + "@" + resolution.Status;
        if (!_flightGapLogged.Add(key))
            return;

        Debug.LogError(
            "[SkillVisual] skill=" + resolution.SkillId +
            " level=" + resolution.Level +
            " status=" + resolution.Status +
            " flyingTime=" + resolution.FlyingTime.ToString("F3") +
            " original has a flying shot (skill.usk) but playback has no flight");
    }

    /// <summary>
    /// Presence probe for the catalog's resolution (<see cref="SkillVisualCatalog.Resolve"/> lists what is missing): true when
    /// the effect-prefab index maps the key to a Resources prefab with a <see cref="BaseEffect"/>. It says nothing itself:
    /// <see cref="SkillVisualPlayback.Play"/> throws for every asset the resolution reports missing.
    /// </summary>
    // The presence probe of the catalog dispatch (SkillVisualEffectDispatch.HasPrefab): false means "not in the prefab
    // catalog". Playback goes through LoadPrefab, which throws.
    internal static bool TryLoadPrefab(string assetKey, out BaseEffect prefab, out string resourcePath)
    {
        prefab = null;
        resourcePath = null;
        EnsureLoaded();
        if (string.IsNullOrEmpty(assetKey) || !_prefabs.TryGetValue(assetKey, out resourcePath))
            return false;

        if (_loaded.TryGetValue(assetKey, out prefab) && prefab != null)
            return true;

        GameObject go = Resources.Load<GameObject>(resourcePath);
        if (go == null)
            return false;

        prefab = go.GetComponent<BaseEffect>();
        if (prefab == null)
            prefab = go.GetComponentInChildren<BaseEffect>(true);
        if (prefab == null)
            return false;

        _loaded[assetKey] = prefab;
        return true;
    }

    /// <summary>The effect prefab of one resolved action; throws with the skill, the key and its Resources path when it cannot load.</summary>
    public static BaseEffect LoadPrefab(string assetKey, int skillId, int level)
    {
        if (TryLoadPrefab(assetKey, out BaseEffect prefab, out string resourcePath))
            return prefab;
        throw new InvalidOperationException(
            "[SkillVisual] skill=" + skillId + " level=" + level + " missing asset=" + assetKey +
            " path=" + (resourcePath ?? "<not in " + Folder + "/effect-prefabs.txt>"));
    }

    static bool Present(string assetKey)
    {
        return true;
    }

    internal static bool HasSpeedDerivedProjectileFlight(SkillVisualResolution resolution)
    {
        if (resolution == null || resolution.FlyingTime > 0f)
            return false;

        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (action.Kind == SkillVisualPartKind.Projectile && action.Speed > 0f)
                return true;
        }

        return false;
    }

    static void EnsureLoaded()
    {
        if (_catalog != null)
            return;

        string root = Path.Combine(Application.streamingAssetsPath, Folder);
        string descPath = Path.Combine(root, "skillgrp-desc.txt");
        string placementPath = Path.Combine(root, "skill-effect-placement.txt");
        string prefabPath = Path.Combine(root, "effect-prefabs.txt");
        string tablePath = Path.Combine(root, "skill-visual-table.txt");
        string h5PlacementPath = Path.Combine(root, "skill-effects-h5-placement.txt");
        if (!File.Exists(descPath) || !File.Exists(placementPath) || !File.Exists(prefabPath) || !File.Exists(tablePath) ||
            !File.Exists(h5PlacementPath))
            throw new InvalidOperationException(
                "[SkillVisual] catalog files missing under " + root +
                " desc=" + File.Exists(descPath) +
                " placement=" + File.Exists(placementPath) +
                " prefabs=" + File.Exists(prefabPath) +
                " table=" + File.Exists(tablePath) +
                " h5placement=" + File.Exists(h5PlacementPath));

        if (!SkillVisualCatalog.TryParse(File.ReadAllText(descPath), File.ReadAllText(placementPath), File.ReadAllText(tablePath), File.ReadAllText(h5PlacementPath), out SkillVisualCatalog catalog, out string error))
            throw new InvalidOperationException("[SkillVisual] catalog parse failed: " + error);

        var prefabs = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] lines = File.ReadAllText(prefabPath).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 2)
                continue;
            if (string.Equals(cols[0], "asset_key", StringComparison.OrdinalIgnoreCase))
                continue;
            prefabs[cols[0].Trim()] = cols[1].Trim();
        }

        if (prefabs.Count == 0)
            throw new InvalidOperationException("[SkillVisual] effect prefab index is empty: " + prefabPath);

        // Published only after everything above held: a throw repeats on the next cast, never a silently empty catalog.
        _prefabs = prefabs;
        _catalog = catalog;
    }
}
