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
/// in <c>StreamingAssets/Data/Meta/icon-exceptions.tsv</c>; a new one fails this test instead of
/// being skipped.
/// </summary>
public sealed class ItemIconResolverEditModeTests
{
    private const string FixturePath = "Tests/EditMode/Fixtures/gm-shop-item-icons.json";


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
        var exceptions = ItemIconExceptionTable.Load();
        var unresolved = new List<string>();
        foreach (string reference in IconReferencesFromItemTables())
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
        var unresolved = new List<string>();
        foreach (var (id, icon) in gmItems)
        {
            if (ItemIconExceptionTable.IsEnumeratedReference(icon))
                continue;
            string name = ItemIconResolver.CleanName(icon);
            if (!onDisk.Contains(name.ToLowerInvariant()))
                continue;
            Texture2D tex = ItemIconResolver.Resolve(id, icon, p => Resources.Load<Texture2D>(p));
            if (tex == null)
                unresolved.Add(id + " " + icon);
        }

        CollectionAssert.IsEmpty(unresolved, "items whose icon PNG exists but did not load: " + string.Join(", ", unresolved.Take(20)));
    }

    [Test]
    public void Gm_shop_items_without_an_icon_file_are_none()
    {
        var onDisk = IconFilesOnDisk();
        var missing = LoadGmItems()
            .Where(r => !onDisk.Contains(ItemIconResolver.CleanName(r.Icon).ToLowerInvariant()))
            .Select(r => ItemIconResolver.CleanName(r.Icon).ToLowerInvariant())
            .Distinct()
            .OrderBy(n => n)
            .ToArray();
        CollectionAssert.IsEmpty(missing);
    }

    /// <summary>Regression for #2129: wrong etcitemgrp icon stems and one missing mask export.</summary>
    [Test]
    public void Issue2129_items_have_icon_names_and_indexed_pngs()
    {
        var onDisk = IconFilesOnDisk();
        var rows = new (int Id, string Icon)[]
        {
            (9162, "icon.etc_sign_i00"),
            (9168, "icon.etc_stone_piece_i00"),
            (9169, "icon.etc_trans_form_i00"),
            (9170, "icon.etc_madicine_bottle_i00"),
            (9171, "icon.etc_wise_man_stone_i00"),
            (9176, "icon.etc_wise_man_stone_i02"),
            (9208, "icon.accessary_mask_of_chaotic_i00"),
        };
        foreach (var (id, icon) in rows)
        {
            string name = ItemIconResolver.CleanName(icon);
            Assert.IsFalse(string.IsNullOrEmpty(name), id + " icon name");
            Assert.IsTrue(onDisk.Contains(name.ToLowerInvariant()), id + " missing png " + name);
            Assert.True(ItemIconIndex.TryGetResourcePath(icon, out string path, out string why), why);
            Assert.IsNotNull(ItemIconResolver.Resolve(id, icon, _ => Texture2D.whiteTexture));
        }
    }

    [Test]
    public void An_item_without_an_icon_name_throws()
    {
        var ex = Assert.Throws<InterludeDataMissingException>(() =>
            ItemIconResolver.Resolve(77, "", _ => throw new AssertionException("must not load")));
        StringAssert.Contains("77", ex.DataId);
    }

    /// <summary>Every icon reference written by the Interlude item tables.</summary>
    static IEnumerable<string> IconReferencesFromItemTables()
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
