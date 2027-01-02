using System.IO;
using System.Reflection;
using NUnit.Framework;
using static L2Slot;
using UnityEngine;

/// <summary>#3007: NPC/private-store stack quantity dialog caps and Interlude systemmsg 72 prompts.</summary>
public sealed class ShopSellQuantity3007EditModeTests
{
    [Test]
    public void Player_bag_sell_caps_at_stack_not_merchant_max()
    {
        var shot = new Product(0, 10, 500, (int)EnumType2.TYPE2_OTHER, 0, 0, 0, 3, 2509);
        int max = ShopQuantityLimits.MaxForTransfer(
            SlotType.PriceSell,
            shot,
            ProductType.SELL,
            modifySell: true);
        Assert.AreEqual(500, max);
        Assert.Less(max, ShopQuantityLimits.MerchantStackableMax);
    }

    [Test]
    public void Merchant_buy_row_stackable_display_1_uses_merchant_cap()
    {
        var row = new Product(0, 0, 1, (int)EnumType2.TYPE2_OTHER, 0, 0, 0, 3, 2509);
        int max = ShopQuantityLimits.MaxForTransfer(
            SlotType.PriceSell,
            row,
            ProductType.BUY,
            modifySell: false);
        Assert.AreEqual(ShopQuantityLimits.MerchantStackableMax, max);
    }

    [Test]
    public void Dealer_stack_question_uses_DialogBox_not_QuantityInput()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts/UI/Game/Merchant/DealerWindow.Trade.Helpers.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("DialogBoxPacketServices.Ensure()", source);
        StringAssert.Contains("ShowNumberPad", source);
        StringAssert.Contains("ShopQuantityLimits.MoveQuantityPrompt", source);
        Assert.IsFalse(source.Contains("QuantityInputPacketServices"));
    }

    [Test]
    public void MoveQuantityPrompt_uses_systemmsg_72_template()
    {
        BindSystemMessages();
        var product = new Product(0, 1, 10, (int)EnumType2.TYPE2_OTHER, 0, 0, 0, 1, 57);
        string prompt = ShopQuantityLimits.MoveQuantityPrompt(product);
        StringAssert.Contains("wish to move", prompt);
        StringAssert.Contains("[item 57]", prompt);
    }

    [Test]
    public void PrivateStore_rows_from_sell_list_map_inventory_object_id()
    {
        var row = new NetPrivateStoreSellRow
        {
            InventoryObjectId = 9001,
            ItemId = 57,
            Count = 2,
            Price = 5,
        };
        var products = InvokeProductsFromSellList(new[] { row });
        Assert.AreEqual(1, products.Count);
        Assert.AreEqual(9001, products[0].ObjId);
        Assert.AreEqual(5, products[0].Price);
    }

    static void BindSystemMessages()
    {
        var table = new SystemMessageTable();
        var dict = new System.Collections.Generic.Dictionary<int, SystemMessageDat>();
        dict[72] = new SystemMessageDat
        {
            Id = 72,
            Message = "How many of your $s1(s) do you wish to move?",
        };
        FieldInfo field = typeof(SystemMessageTable).GetField("_systemMessages", BindingFlags.NonPublic | BindingFlags.Instance);
        field?.SetValue(table, dict);
        TablePacketServices.Bind(systemMessages: table);
    }

    static System.Collections.Generic.List<Product> InvokeProductsFromSellList(NetPrivateStoreSellRow[] items)
    {
        MethodInfo method = typeof(NetPrivateStoreUi).GetMethod(
            "ProductsFromSellList",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(method);
        return (System.Collections.Generic.List<Product>)method.Invoke(null, new object[] { items });
    }
}