using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// FIN-1049: live StatusUpdate load gauges + ground drop labels / HideDropItem option.
/// </summary>
public sealed class Fin1049WeightGaugeDropLabelsEditModeTests
{
    const string RepoRoot = "Assets/Scripts";

    [Test]
    public void StatusUpdate_load_attributes_refresh_inventory_and_character_gauges()
    {
        string combat = Read("Game/Manager/WorldCombat.Ops.Helpers.cs");
        StringAssert.Contains("StatusUpdateLoadAttributes.TryApply", combat);
        StringAssert.Contains("PlayerLoadGaugeUiRefresh.RefreshIfLocalPlayer", combat);
        StringAssert.Contains("RefreshWeightGauge", Read("UI/Game/CharacterInfoWindow.Values.Core.cs"));
        StringAssert.DoesNotContain("case AttributeType.CUR_LOAD:\n                    ((PlayerStats) stats).CurrWeight",
            combat);
    }

    [Test]
    public void AppliedGameOptions_exposes_hide_dropped_items_pref()
    {
        StringAssert.Contains("HideDroppedItemsKey", Read("Fineage.UI/Options/AppliedGameOptions.cs"));
        StringAssert.Contains("HideDroppedItems()", Read("Fineage.UI/Options/AppliedGameOptions.cs"));
        StringAssert.Contains("AppliedGameOptions.HideDroppedItems()", Read("Game/Item/DropVisual/GroundDropItemLabelDrawer.cs"));
    }

    [Test]
    public void GroundDropItemLabelText_formats_adena_and_stacks()
    {
        Assert.IsTrue(GroundDropItemLabelText.IsAdena(57));
        Assert.IsFalse(GroundDropItemLabelText.IsAdena(1));

        var go = new GameObject("drop_test");
        var item = go.AddComponent<ItemEntity>();
        item.Setup(1, 57, 12345, stackable: true, Vector3.zero, Vector3.zero);
        Assert.AreEqual(ToolTipsUtils.ConvertToPrice(12345), GroundDropItemLabelText.Format(item));

        Object.DestroyImmediate(go);
    }

    [Test]
    public void StatusUpdateLoadAttributes_updates_player_stats()
    {
        var stats = new PlayerStats();
        Assert.IsTrue(StatusUpdateLoadAttributes.TryApply(stats, (int)StatusUpdate.AttributeType.CUR_LOAD, 400));
        Assert.IsTrue(StatusUpdateLoadAttributes.TryApply(stats, (int)StatusUpdate.AttributeType.MAX_LOAD, 1000));
        Assert.AreEqual(400, stats.CurrWeight);
        Assert.AreEqual(1000, stats.MaxWeight);
        Assert.IsFalse(StatusUpdateLoadAttributes.TryApply(stats, (int)StatusUpdate.AttributeType.STR, 10));
    }

    static string Read(string relative) =>
        File.ReadAllText(Path.Combine(RepoRoot, relative));
}