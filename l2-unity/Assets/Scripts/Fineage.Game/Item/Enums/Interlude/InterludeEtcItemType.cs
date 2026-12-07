using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The etc-item kind as the server defines it, not as the client can guess it.
///
/// Interlude's <c>etcitemgrp.dat</c> has no <c>etcitem_type</c>, and a kind derived from drop art,
/// drop sound or an icon is a guess: it breaks the moment a new item is drawn differently. The
/// kind is a server rule (Mobius CT 0 <c>stats/items/*.xml</c>), so it ships as a generated table,
/// <c>StreamingAssets/Data/Meta/EtcItemType_Interlude.tsv</c>, written by
/// <c>tools/interlude-extract/build_etcitem_type.py</c>:
///
/// <code>
/// id&lt;TAB&gt;kind&lt;TAB&gt;source
/// 731 scrl_enchant_wp mobius
/// 1835 soul_shot mobius:action:SOULSHOT
/// 10021 bless_scrl_enchant_wp client:row-identical-to:6569
/// </code>
///
/// Shots are typed by the server's own shot rule (Mobius <c>default_action</c> SOULSHOT /
/// SPIRITSHOT / FISHINGSHOT and the <c>*Shot(s)</c> handler) because Mobius does not put an
/// <c>etcitem_type</c> on them; that is the same rule the zone uses.
///
/// The 36 ids the pinned datapack does not describe (<c>source</c> starts with <c>client</c>)
/// take the kind of the server row their whole client row duplicates — every <c>etcitemgrp</c>
/// column identical — so blessed scrolls stay blessed. The kind is never read from the item's
/// art, sound, icon or name. An id with no row is logged by id and reported as
/// <see cref="Unknown"/>; nothing is defaulted.
/// </summary>
public static class InterludeEtcItemType
{
    public const string None = "none";
    public const string Unknown = "unknown";

    /// <summary>Relative to <c>Application.streamingAssetsPath</c>.</summary>
    public const string TableRelativePath = "Data/Meta/EtcItemType_Interlude.tsv";

    static Dictionary<int, string> _kinds;
    static string _loadedPath;

    /// <summary>Test seam: forget the loaded table so the next call re-reads it.</summary>
    public static void ResetForTests() => _kinds = null;

    /// <summary>The generated kind table; loads it once from StreamingAssets.</summary>
    public static IReadOnlyDictionary<int, string> Kinds
    {
        get
        {
            EnsureLoaded();
            return _kinds;
        }
    }

    public static string Classify(int itemId)
    {
        EnsureLoaded();
        if (_kinds != null && _kinds.TryGetValue(itemId, out string kind))
            return kind;

        Debug.LogError("[EtcItemType] item " + itemId + ": no row in " + (_loadedPath ?? TableRelativePath)
            + "; the etc-item kind comes from the Mobius CT 0 templates via"
            + " tools/interlude-extract/build_etcitem_type.py, and this id is not in the table."
            + " Regenerate it, or list the item with its source if the server does not describe it.");
        return Unknown;
    }

    static void EnsureLoaded()
    {
        if (_kinds != null)
            return;

        _loadedPath = Path.Combine(Application.streamingAssetsPath, TableRelativePath);
        var kinds = new Dictionary<int, string>();
        if (!File.Exists(_loadedPath))
        {
            // Left null on purpose: a later call retries instead of caching an empty table that
            // would turn every item into an error.
            Debug.LogError("[EtcItemType] missing generated table " + _loadedPath
                + "; run tools/interlude-extract/build_etcitem_type.py");
            return;
        }

        try
        {
            string[] lines = File.ReadAllLines(_loadedPath);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] cells = line.Split('\t');
                if (cells.Length < 2 || !int.TryParse(cells[0], out int id) || string.IsNullOrEmpty(cells[1]))
                {
                    Debug.LogError("[EtcItemType] " + _loadedPath + ": cannot read row '" + line
                        + "'; expected id<TAB>kind<TAB>source");
                    continue;
                }
                kinds[id] = cells[1];
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[EtcItemType] " + _loadedPath + ": reading the kind table failed: " + ex.Message);
            return;
        }

        _kinds = kinds;
    }
}
