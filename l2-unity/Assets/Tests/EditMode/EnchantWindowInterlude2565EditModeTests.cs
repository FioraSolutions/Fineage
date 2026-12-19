using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2565: ItemEnchantWnd Interlude interaction (drag-only fill, deferred bag reveal, no +N slot badges).
/// </summary>
public sealed class EnchantWindowInterlude2565EditModeTests
{
    static string RepoRoot() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    [Test]
    public void EnchantInventoryRevealPolicy_defers_publish_until_end_roll()
    {
        EnchantInventoryRevealPolicy.BeginRoll();
        Assert.IsTrue(EnchantInventoryRevealPolicy.ShouldDeferPublish);
        EnchantInventoryRevealPolicy.NoteDeferredPublish();
        EnchantInventoryRevealPolicy.EndRoll();
        Assert.IsFalse(EnchantInventoryRevealPolicy.ShouldDeferPublish);
        Assert.IsTrue(EnchantInventoryRevealPolicy.ConsumePendingPublish());
    }

    [Test]
    public void Inventory_slot_click_does_not_auto_fill_enchant_window()
    {
        string[] paths =
        {
            "l2-unity/Assets/Scripts/UI/Game/Inventory/InventorySlot.Clicks.Core.cs",
            "l2-unity/Assets/Scripts/UI/Game/Inventory/InventorySlot.Clicks.Helpers.cs",
            "l2-unity/Assets/Scripts/UI/Game/Inventory/GearSlot.Core.cs",
        };
        foreach (string relative in paths)
        {
            string path = Path.Combine(RepoRoot(), relative);
            Assert.IsTrue(File.Exists(path), path);
            string source = File.ReadAllText(path);
            Assert.IsFalse(source.Contains("TryGiveToEnchant"), relative);
            Assert.IsFalse(source.Contains("AddEnchantItem"), relative);
        }
    }

    [Test]
    public void Inventory_slot_does_not_draw_enchant_level_overlay()
    {
        string path = Path.Combine(RepoRoot(),
            "l2-unity/Assets/Scripts/UI/Game/Inventory/InventorySlot.Helpers.cs");
        Assert.IsTrue(File.Exists(path), path);
        string source = File.ReadAllText(path);
        Assert.IsFalse(source.Contains("new Label { name = \"EnchantMark\""));
        Assert.IsFalse(source.Contains("mark.text = \"+\" + _enchantLevel"));
    }

    [Test]
    public void Enchant_window_uxml_matches_interlude_itemenchant_back_and_no_progress_gauge()
    {
        string path = Path.Combine(RepoRoot(),
            "l2-unity/Assets/Resources/Data/UI/_Elements/Game/ItemEnchant/EnchantWindow.uxml");
        Assert.IsTrue(File.Exists(path), path);
        string uxml = File.ReadAllText(path);
        StringAssert.Contains("itemenchant_back", uxml);
        StringAssert.Contains("256px", uxml);
        StringAssert.Contains("401px", uxml);
        StringAssert.Contains("display: none", uxml);
        Assert.IsFalse(uxml.Contains("Gauge_DF_Attribute_Earth"));
    }

    [Test]
    public void ItemEnchantWnd_layout_catalog_exists()
    {
        string path = Path.Combine(RepoRoot(),
            "l2-unity/docs/ui-original/ItemEnchantWnd.json");
        Assert.IsTrue(File.Exists(path), path);
        string json = File.ReadAllText(path);
        StringAssert.Contains("itemenchant_back", json);
        StringAssert.Contains("\"name\": \"ItemWnd\"", json);
        Assert.IsFalse(json.Contains("ProgressBar"));
    }

    [Test]
    public void Book_still_applies_enchant_while_publish_is_deferred()
    {
        var book = new CharacterInventory();
        book.Replace(new[]
        {
            new CharacterInventory.Row
            {
                ObjectId = 10,
                ItemId = 1,
                Count = 1,
                EnchantLevel = 3,
                EquippedSlot = -1,
                BodySlot = "rhand",
                Kind = "weapon"
            }
        }, 1, new List<string>());

        EnchantInventoryRevealPolicy.BeginRoll();
        CharacterInventory.ApplyStatus status = book.Apply(new[]
        {
            new CharacterInventory.Change
            {
                Code = CharacterInventory.Modify,
                Row = new CharacterInventory.Row
                {
                    ObjectId = 10,
                    ItemId = 1,
                    Count = 1,
                    EnchantLevel = 4,
                    EquippedSlot = -1,
                    BodySlot = "rhand",
                    Kind = "weapon"
                }
            }
        }, 2, new List<string>());
        Assert.AreEqual(CharacterInventory.ApplyStatus.Applied, status);
        CharacterInventory.Row[] rows = book.BagRows();
        Assert.AreEqual(4, rows[0].EnchantLevel);
        EnchantInventoryRevealPolicy.EndRoll();
    }
}