using NUnit.Framework;

/// <summary>
/// Interlude EtcItemgrp columns must feed ConsumeType so shop stackables
/// (Mana Potion 728) open the quantity dialog, and the etc-item kind must come from the
/// generated server table so UseItem never NREs on an untyped item.
/// </summary>
public sealed class InterludeEtcItemConsumeEditModeTests
{
    [Test]
    public void FromInterludeStackable_MapsPotionAndAdenaColumns()
    {
        Assert.AreEqual(ConsumeCategory.Normal, ConsumeType.FromInterludeStackable(0));
        Assert.AreEqual(ConsumeCategory.Stackable, ConsumeType.FromInterludeStackable(2));
        Assert.AreEqual(ConsumeCategory.Asset, ConsumeType.FromInterludeStackable(3));
        Assert.AreEqual(ConsumeCategory.Normal, ConsumeType.FromInterludeStackable(99));
    }

    [Test]
    public void IsScrollType_NullOrPotion_IsNotAnEnchantScroll()
    {
        Assert.IsFalse(NetEnchant.IsScrollType(null));
        Assert.IsFalse(NetEnchant.IsScrollType(""));
        Assert.IsFalse(NetEnchant.IsScrollType("potion"));
        Assert.IsFalse(NetEnchant.IsScrollType("none"));
        Assert.IsTrue(NetEnchant.IsScrollType("scrl_enchant_wp"));
    }

    [Test]
    public void PromoteServerStackable_OnlyPromotesNormal()
    {
        Assert.AreEqual(ConsumeCategory.Stackable, ConsumeType.PromoteServerStackable(ConsumeCategory.Normal));
        Assert.AreEqual(ConsumeCategory.Stackable, ConsumeType.PromoteServerStackable(ConsumeCategory.Stackable));
        Assert.AreEqual(ConsumeCategory.Asset, ConsumeType.PromoteServerStackable(ConsumeCategory.Asset));
    }

    [Test]
    public void ReadStackableOverrideIds_SkipsCommentsAndKeepsLifeStonesAndSagaBooks()
    {
        string[] lines =
        {
            "# comment",
            "",
            "7093",
            "  8723  Life Stone",
            "# 9999",
            "0",
            "-4",
            "8762"
        };
        var ids = new System.Collections.Generic.List<int>(ConsumeType.ReadStackableOverrideIds(lines));
        CollectionAssert.AreEqual(new[] { 7093, 8723, 8762 }, ids);
    }
}
