using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Every item the GM shop sells must resolve its icon texture; an item whose PNG is not in the client logs an
/// error naming the item id and the expected path. The GM item list is a fixture generated from the backend GM
/// shop pages plus the original client item tables (see the "description" field of the fixture).
/// </summary>
public sealed class ItemIconResolverEditModeTests
{
    private const string FixturePath = "Tests/EditMode/Fixtures/gm-shop-item-icons.json";

    // GM-shop icons with no original texture anywhere; they keep the placeholder and log the error.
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
        string dir = Path.Combine(Application.dataPath, "Resources", ItemIconResolver.IconFolder);
        return new HashSet<string>(
            Directory.GetFiles(dir, "*.png").Select(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant()));
    }

    [Test]
    public void ResourcePath_matches_the_icon_folder_and_strips_the_icon_prefix()
    {
        Assert.AreEqual("Data/SysTextures/Icon/etc_adena_i00", ItemIconResolver.ResourcePath("icon.etc_adena_i00"));
        Assert.AreEqual(
            "Assets/Resources/Data/SysTextures/Icon/etc_adena_i00.png",
            ItemIconResolver.ExpectedAssetPath("icon.etc_adena_i00"));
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
                    id, icon, n => Resources.Load<Texture2D>(ItemIconResolver.ResourcePath(n)), placeholder, errors.Add);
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
    public void A_missing_icon_returns_the_placeholder_and_logs_the_item_id_and_expected_path()
    {
        var placeholder = new Texture2D(1, 1);
        var errors = new List<string>();
        try
        {
            Texture2D tex = ItemIconResolver.Resolve(
                9208, "icon.accessary_mask_of_chaotic_i00", n => null, placeholder, errors.Add);
            Assert.AreSame(placeholder, tex);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(placeholder);
        }

        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("item 9208", errors[0]);
        StringAssert.Contains("Assets/Resources/Data/SysTextures/Icon/accessary_mask_of_chaotic_i00.png", errors[0]);
    }

    [Test]
    public void An_item_without_an_icon_name_logs_an_error_too()
    {
        var errors = new List<string>();
        Texture2D tex = ItemIconResolver.Resolve(77, "", n => throw new AssertionException("must not load"), null, errors.Add);
        Assert.IsNull(tex);
        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("item 77", errors[0]);
    }
}
