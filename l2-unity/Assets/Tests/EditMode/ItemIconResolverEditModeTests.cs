using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Every icon a client item table names must resolve through <see cref="ItemIconIndex"/> to a file
/// that exists. UE2 object names are case-insensitive and the PNGs carry one canonical name from
/// the original Icon.utx, so the resolution goes through the committed manifest rather than a
/// direct Resources.Load of the reference. Names the shipped Icon.utx cannot serve are enumerated
/// in <c>Docs/interlude-ref/world/icon-exceptions.tsv</c>; a new one fails this test instead of
/// being skipped.
/// </summary>
public sealed class ItemIconResolverEditModeTests
{
    private const string FixturePath = "Tests/EditMode/Fixtures/gm-shop-item-icons.json";

    // GM-shop icons the original client cannot serve; they keep the placeholder and log the error.
    private static readonly string[] KnownMissingIcons = { "accessary_mask_of_chaotic_i00" };

    private static List<(int Id, string Icon)> LoadGmItems()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, FixturePath));
        int items = json.IndexOf("\"items\"", StringComparison.Ordinal);
        Assert.GreaterOrEqual(items, 0, "fixture has no items array");
        // Rows are [id,"icon.name"].
        return Regex.Matches(json.Substring(items), "\\[(\\d+),\"([^\"]+)\"\\]")
            .Select(m => (int.Parse(m.Groups[1].Value), m.Groups[2].Value))
            .ToList();
    }

    private static HashSet<string> IconFilesOnDisk()
    {
        string dir = Path.Combine(Application.dataPath, "Resources", ItemIconIndex.Folder);
        return new HashSet<string>(
            Directory.GetFiles(dir, "*.png").Select(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant()));
    }

    [Test]
    public void ResourcePath_is_the_manifest_stem_not_the_reference()
    {
        Assert.True(ItemIconIndex.TryGetResourcePath("icon.etc_adena_i00", out string path, out string why), why);
        Assert.AreEqual("Data/SysTextures/Icon/etc_adena_i00", path);
        Assert.AreEqual("Assets/Resources/Data/SysTextures/Icon/etc_adena_i00.png",
            ItemIconResolver.ExpectedAssetPath("icon.etc_adena_i00"));
    }

    [Test]
    public void Resolution_ignores_reference_case_because_ue2_names_do()
    {
        Assert.True(ItemIconIndex.TryGetResourcePath("icon.ETC_ADENA_I00", out string upper, out string whyUpper), whyUpper);
        Assert.True(ItemIconIndex.TryGetResourcePath("BranchIcon.Icon.etc_adena_i00", out string prefixed, out string whyPrefixed), whyPrefixed);
        Assert.AreEqual(upper, prefixed);
    }

    [Test]
    public void Every_icon_name_in_the_item_tables_resolves_or_is_an_enumerated_exception()
    {
        var onDisk = IconFilesOnDisk();
        var exceptions = ItemIconExceptions.Load();
        var unresolved = new List<string>();
        foreach (string reference in ItemIconExceptions.References())
        {
            string name = ItemIconIndex.ObjectName(reference);
            if (onDisk.Contains(name.ToLowerInvariant()))
            {
                if (!ItemIconIndex.TryGetResourcePath(reference, out _, out string why))
                    unresolved.Add(reference + ": " + why);
                continue;
            }
            if (!exceptions.Contains(reference))
                unresolved.Add(reference + ": no icon file and not an enumerated exception");
        }
        CollectionAssert.IsEmpty(unresolved, "unresolved icon references");
    }

    [Test]
    public void Two_files_that_differ_only_by_case_are_an_error_not_a_first_pick()
    {
        var manifest = ItemIconIndex.Collisions;
        foreach (var pair in manifest)
            Assert.Fail("icon name '" + pair.Key + "' is held by " + string.Join(", ", pair.Value));
    }

    [Test]
    public void Every_gm_shop_item_with_an_icon_file_resolves_its_texture_and_logs_nothing()
    {
        var gmItems = LoadGmItems();
        Assert.Greater(gmItems.Count, 4000, "GM shop fixture looks truncated");
        var onDisk = IconFilesOnDisk();
        var placeholder = new Texture2D(1, 1);
        var errors = new List<string>();
        var unresolved = new List<string>();
        try
        {
            foreach (var (id, icon) in gmItems)
            {
                string name = ItemIconResolver.CleanName(icon);
                if (!onDisk.Contains(name.ToLowerInvariant()))
                    continue;
                Texture2D tex = ItemIconResolver.Resolve(
                    id, icon, p => Resources.Load<Texture2D>(p), placeholder, errors.Add);
                if (tex == null || ReferenceEquals(tex, placeholder))
                    unresolved.Add(id + " " + icon);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(placeholder);
        }

        CollectionAssert.IsEmpty(unresolved, "items whose icon PNG exists but did not load: " + string.Join(", ", unresolved.Take(20)));
        CollectionAssert.IsEmpty(errors);
    }

    [Test]
    public void Gm_shop_items_without_an_icon_file_are_exactly_the_known_missing_icons()
    {
        var onDisk = IconFilesOnDisk();
        var missing = LoadGmItems()
            .Where(r => !onDisk.Contains(ItemIconResolver.CleanName(r.Icon).ToLowerInvariant()))
            .Select(r => ItemIconResolver.CleanName(r.Icon).ToLowerInvariant())
            .Distinct()
            .OrderBy(n => n)
            .ToArray();
        CollectionAssert.AreEqual(KnownMissingIcons, missing);
    }

    [Test]
    public void A_missing_icon_returns_the_placeholder_and_logs_the_reference_and_the_reason()
    {
        var placeholder = new Texture2D(1, 1);
        var errors = new List<string>();
        try
        {
            Texture2D tex = ItemIconResolver.Resolve(
                9208, "icon.accessary_mask_of_chaotic_i00", p => null, placeholder, errors.Add);
            Assert.AreSame(placeholder, tex);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(placeholder);
        }

        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("item 9208", errors[0]);
        StringAssert.Contains("icon.accessary_mask_of_chaotic_i00", errors[0]);
        StringAssert.Contains("no icon file named 'accessary_mask_of_chaotic_i00'", errors[0]);
    }

    [Test]
    public void An_item_without_an_icon_name_logs_an_error_too()
    {
        var errors = new List<string>();
        Texture2D tex = ItemIconResolver.Resolve(77, "", p => throw new AssertionException("must not load"), null, errors.Add);
        Assert.IsNull(tex);
        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("item 77", errors[0]);
    }
}

/// <summary>
/// The enumerated icon references the shipped Index.utx cannot serve, read from the committed
/// exception table. A reference outside this set is a gap, not a known miss.
/// </summary>
public static class ItemIconExceptions
{
    public const string TablePath = "../docs/interlude-ref/world/icon-exceptions.tsv";

    static HashSet<string> _references;

    static string ResolvedTablePath() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, TablePath));

    public static HashSet<string> Load()
    {
        if (_references != null)
            return _references;
        _references = new HashSet<string>(StringComparer.Ordinal);
        string path = ResolvedTablePath();
        if (!File.Exists(path))
        {
            Debug.LogError("[IconIndex] exception table missing: " + path);
            return _references;
        }
        foreach (string line in File.ReadAllLines(path))
        {
            if (line.Length == 0 || line[0] == '#' || line.StartsWith("reference\t", StringComparison.Ordinal))
                continue;
            int tab = line.IndexOf('\t');
            if (tab > 0)
                _references.Add(line.Substring(0, tab));
        }
        // An empty table would make every unresolvable name look like a gap, so say it loudly.
        if (_references.Count == 0)
            Debug.LogError("[IconIndex] exception table is empty: " + path);
        return _references;
    }

    /// <summary>Every icon reference written by the Interlude item tables.</summary>
    public static IEnumerable<string> References()
    {
        string meta = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        foreach (string table in new[]
                 {
                     "Weapongrp_interlude.txt", "Armorgrp_interlude.txt", "EtcItemgrp_interlude.txt",
                 })
        {
            string path = Path.Combine(meta, table);
            if (!File.Exists(path))
                continue;
            string[] lines = File.ReadAllLines(path);
            if (lines.Length == 0)
                continue;
            string[] head = lines[0].Split('\t');
            int[] columns = head
                .Select((name, index) => (name, index))
                .Where(p => p.name.StartsWith("icon", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.index)
                .ToArray();
            for (int i = 1; i < lines.Length; i++)
            {
                string[] cells = lines[i].Split('\t');
                foreach (int column in columns)
                {
                    if (column >= cells.Length)
                        continue;
                    string value = cells[column].Trim();
                    if (value.Length > 0)
                        yield return value;
                }
            }
        }
    }
}
