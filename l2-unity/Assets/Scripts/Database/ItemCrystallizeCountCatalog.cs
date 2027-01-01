using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Mobius <c>ItemTemplate.crystal_count</c> for crystallizable items (Interlude).
/// Sourced from the same export as Fineage-Backend <c>data/items.json</c>.
/// </summary>
public static class ItemCrystallizeCountCatalog
{
    public const string InterludeRelativePath = "Data/Meta/item-crystallize-count-interlude.tsv";

    static Dictionary<int, int> _counts;
    static bool _loadAttempted;

    public static bool TryGetBaseCrystalCount(int itemId, out int crystalCount)
    {
        EnsureLoaded();
        if (_counts == null)
        {
            crystalCount = 0;
            return false;
        }

        return _counts.TryGetValue(itemId, out crystalCount);
    }

    static void EnsureLoaded()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;

        string path = Path.Combine(Application.streamingAssetsPath, InterludeRelativePath);
        if (!File.Exists(path))
        {
            Debug.LogError(
                "[Crystallize] Missing crystal count table path=\""
                + path
                + "\"; crystallize preview and eligibility cannot resolve yields.");
            return;
        }

        _counts = new Dictionary<int, int>();
        foreach (string line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
                continue;
            string[] parts = line.Split('\t');
            if (parts.Length < 2
                || !int.TryParse(parts[0], out int itemId)
                || !int.TryParse(parts[1], out int count))
                continue;
            _counts[itemId] = count;
        }
    }
}